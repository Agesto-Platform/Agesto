using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using MicroERP.Api.Http;

namespace MicroERP.Tests.Http;

/// <summary>Compressão das respostas JSON, menos nas rotas que devolvem token.</summary>
public sealed class CompressaoDeRespostasTests
{
    private const string Json = "{\"success\":true,\"message\":\"ok\",\"data\":[\"cliente\",\"cliente\",\"cliente\",\"cliente\"]}";

    [Theory]
    [InlineData("/api/sync/carga", true)]
    [InlineData("/api/admin/empresas", true)]
    [InlineData("/api/authx", true)]
    [InlineData("/api/auth/login", false)]
    [InlineData("/API/AUTH/login", false)]
    [InlineData("/api/admin/auth/login", false)]
    public void DeveComprimir_SoForaDasRotasDeToken(string caminho, bool esperado)
        => Assert.Equal(esperado, CompressaoDeRespostas.DeveComprimir(new PathString(caminho)));

    [Fact]
    public async Task RotaComum_ComGzipAceito_SaiComprimida()
    {
        var (contexto, corpo) = await Executar("/api/sync/carga", "gzip");

        Assert.Equal("gzip", contexto.Response.Headers.ContentEncoding.ToString());
        using var gzip = new GZipStream(new MemoryStream(corpo), CompressionMode.Decompress);
        using var leitor = new StreamReader(gzip, Encoding.UTF8);
        Assert.Equal(Json, await leitor.ReadToEndAsync());
    }

    [Fact]
    public async Task NavegadorQueAceitaBrotli_RecebeGzip()
    {
        // Brotli custa mais CPU que gzip com 0,1 CPU (teste de carga de 10/12/2026).
        var (contexto, _) = await Executar("/api/sync/carga", "gzip, deflate, br, zstd");

        Assert.Equal("gzip", contexto.Response.Headers.ContentEncoding.ToString());
    }

    [Theory]
    [InlineData("/api/auth/login", "gzip, br")]
    [InlineData("/api/sync/carga", "")]
    public async Task RotaDeTokenOuClienteSemCompressao_SaiSemComprimir(string caminho, string aceita)
    {
        var (contexto, corpo) = await Executar(caminho, aceita);

        Assert.True(string.IsNullOrEmpty(contexto.Response.Headers.ContentEncoding.ToString()));
        Assert.Equal(Json, Encoding.UTF8.GetString(corpo));
    }

    private static async Task<(HttpContext Contexto, byte[] Corpo)> Executar(string caminho, string aceita)
    {
        var servicos = new ServiceCollection().AddLogging().AddCompressaoDeRespostas().BuildServiceProvider();
        var app = new ApplicationBuilder(servicos);
        app.UseCompressaoDeRespostas();
        app.Run(async contexto =>
        {
            contexto.Response.ContentType = "application/json; charset=utf-8";
            await contexto.Response.WriteAsync(Json);
        });

        var contexto = new DefaultHttpContext { RequestServices = servicos };
        contexto.Request.Path = caminho;
        if (aceita.Length > 0) contexto.Request.Headers.AcceptEncoding = aceita;
        var corpo = new MemoryStream();
        contexto.Response.Body = corpo;

        await app.Build()(contexto);
        return (contexto, corpo.ToArray());
    }
}
