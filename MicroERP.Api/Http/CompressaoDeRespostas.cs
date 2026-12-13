using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;

namespace MicroERP.Api.Http;

/// <summary>
/// Comprime as respostas JSON com gzip quando o cliente aceita (navegador e app aceitam).
/// No teste de carga de 10/12/2026, a Carga do app caiu de 104 KB para 12,6 KB:
/// o tráfego de saída do Render (5 GB/mês no plano grátis) cai cerca de 7 vezes.
/// Só gzip, no nível mais rápido: com 0,1 CPU, o gzip tirou de 8% a 11% da vazão da
/// Carga, e o Brotli, de 20% a 28%. Os navegadores aceitam Brotli, então ele fica de
/// fora de propósito: assim recebem gzip.
/// </summary>
public static class CompressaoDeRespostas
{
    // Respostas que levam token de sessão ficam sem compressão, por precaução contra
    // ataques que deduzem segredos pelo tamanho da resposta comprimida (BREACH).
    private static readonly PathString[] RotasSemCompressao =
    [
        new("/api/auth"),
        new("/api/admin/auth"),
    ];

    public static IServiceCollection AddCompressaoDeRespostas(this IServiceCollection services)
    {
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<GzipCompressionProvider>();
        });
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        return services;
    }

    public static IApplicationBuilder UseCompressaoDeRespostas(this IApplicationBuilder app)
        => app.UseWhen(context => DeveComprimir(context.Request.Path), ramo => ramo.UseResponseCompression());

    public static bool DeveComprimir(PathString caminho)
        => !RotasSemCompressao.Any(rota => caminho.StartsWithSegments(rota, StringComparison.OrdinalIgnoreCase));
}
