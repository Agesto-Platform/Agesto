using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using MicroERP.Api.DTOs;
using MicroERP.Api.Http;
using Npgsql;

namespace MicroERP.Tests.Http;

/// <summary>SEG-06: erros no envelope e datas sem fuso tratadas como UTC.</summary>
public sealed class RespostasDeErroTests
{
    [Fact]
    public void CorpoGrandeDemais_Vira413ComMensagem()
    {
        var (status, mensagem) = RespostasDeErro.Traduzir(new BadHttpRequestException("grande", StatusCodes.Status413PayloadTooLarge));
        Assert.Equal(413, status);
        Assert.Contains("grande demais", mensagem);
    }

    [Fact]
    public void CaractereNulNoTexto_Vira400()
    {
        var pg = new PostgresException("invalid byte sequence", "ERROR", "ERROR", PostgresErrorCodes.CharacterNotInRepertoire);
        var (status, mensagem) = RespostasDeErro.Traduzir(new DbUpdateException("falha", pg));
        Assert.Equal(400, status);
        Assert.Equal("Texto com caractere inválido.", mensagem);
    }

    [Fact]
    public void ExcecaoQualquer_Vira500SemDetalhe()
    {
        var (status, mensagem) = RespostasDeErro.Traduzir(new InvalidOperationException("detalhe interno"));
        Assert.Equal(500, status);
        Assert.Equal(RespostasDeErro.MensagemErroInterno, mensagem);
    }

    [Theory]
    [InlineData(401, "Sessão expirada ou inválida. Entre de novo.")]
    [InlineData(403, "Sem permissão para esta ação.")]
    [InlineData(404, "Recurso não encontrado.")]
    [InlineData(405, "Método não permitido para esta rota.")]
    [InlineData(415, "Formato não suportado. Envie JSON.")]
    [InlineData(503, RespostasDeErro.MensagemErroInterno)]
    public void StatusSemCorpo_GanhaMensagem(int status, string mensagem)
        => Assert.Equal(mensagem, RespostasDeErro.MensagemDoStatus(status));

    [Theory]
    [InlineData("\"2026-01-01T00:00:00\"", "2026-01-01T00:00:00Z")]
    [InlineData("\"2026-01-01T00:00:00Z\"", "2026-01-01T00:00:00Z")]
    [InlineData("\"2026-01-01T03:00:00-03:00\"", "2026-01-01T06:00:00Z")]
    public void DataNoCorpo_ViraUtc(string json, string esperado)
    {
        var opcoes = new JsonSerializerOptions();
        opcoes.Converters.Add(new DataUtcJsonConverter());

        var data = JsonSerializer.Deserialize<DateTime?>(json, opcoes)!.Value;

        Assert.Equal(DateTimeKind.Utc, data.Kind);
        Assert.Equal(DateTime.Parse(esperado, null, System.Globalization.DateTimeStyles.AdjustToUniversal), data);
    }

    [Fact]
    public void PaginaAlemDoTeto_EhInvalida()
    {
        var consulta = new PaginacaoQuery { Pagina = int.MaxValue, Tamanho = 100 };
        var erros = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        var valido = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            consulta, new(consulta), erros, validateAllProperties: true);
        Assert.False(valido);
        Assert.Contains(erros, e => e.ErrorMessage == "Página inválida.");
    }
}
