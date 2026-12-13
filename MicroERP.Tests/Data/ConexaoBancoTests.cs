using MicroERP.Api.Data;
using Npgsql;

namespace MicroERP.Tests.Data;

// PERF-01: o pool da API fica abaixo do limite do pooler do Supabase (15 em modo sessão).
public sealed class ConexaoBancoTests
{
    private const string Supabase =
        "Host=aws-0-sa-east-1.pooler.supabase.com;Port=5432;Database=postgres;Username=agesto_api.ref;Password=x;SSL Mode=Require";

    [Fact]
    public void SemTetoNaConnectionString_AplicaOPadrao()
    {
        var resultado = new NpgsqlConnectionStringBuilder(ConexaoBanco.LimitarPool(Supabase));

        Assert.Equal(ConexaoBanco.MaxPoolSizePadrao, resultado.MaxPoolSize);
        Assert.True(resultado.MaxPoolSize < 15);
        Assert.Equal("aws-0-sa-east-1.pooler.supabase.com", resultado.Host);
        Assert.Equal("agesto_api.ref", resultado.Username);
        Assert.Equal("x", resultado.Password);
    }

    [Fact]
    public void TetoConfigurado_SubstituiOPadrao()
    {
        var resultado = new NpgsqlConnectionStringBuilder(ConexaoBanco.LimitarPool(Supabase, 6));

        Assert.Equal(6, resultado.MaxPoolSize);
    }

    [Theory]
    [InlineData("Maximum Pool Size=40")]
    [InlineData("MaxPoolSize=40")]
    [InlineData("max pool size=40")]
    public void TetoExplicitoNaConnectionString_Vence(string teto)
    {
        var original = $"{Supabase};{teto}";

        Assert.Equal(original, ConexaoBanco.LimitarPool(original));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void SemConnectionString_DevolveComoVeio(string? vazia)
    {
        Assert.Equal(vazia, ConexaoBanco.LimitarPool(vazia));
    }
}
