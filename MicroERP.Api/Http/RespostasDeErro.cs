using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;
using MicroERP.Api.DTOs;
using Npgsql;

namespace MicroERP.Api.Http;

/// <summary>
/// Todo erro sai no envelope <see cref="ApiResponse"/> (SEG-06, API-01): exceção não
/// tratada, 401/403/404/405/413/415 do próprio ASP.NET e respostas sem corpo. Antes
/// esses casos voltavam vazios, e web e app só conseguiam mostrar "Erro 500".
/// </summary>
public static class RespostasDeErro
{
    public const string MensagemErroInterno = "Erro interno. Tente novamente.";

    public static WebApplication UseRespostasDeErro(this WebApplication app)
    {
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            ExceptionHandler = async context =>
            {
                var erro = context.Features.Get<IExceptionHandlerFeature>()?.Error;
                var (status, mensagem) = Traduzir(erro);
                context.Response.StatusCode = status;
                await context.Response.WriteAsJsonAsync(new ApiResponse { Success = false, Message = mensagem });
            }
        });

        // Resposta de erro sem corpo (rota inexistente, falta de token, método errado...).
        app.UseStatusCodePages(async contexto =>
        {
            var resposta = contexto.HttpContext.Response;
            await resposta.WriteAsJsonAsync(new ApiResponse { Success = false, Message = MensagemDoStatus(resposta.StatusCode) });
        });

        return app;
    }

    /// <summary>Status e mensagem de uma exceção que escapou dos controllers.</summary>
    public static (int Status, string Mensagem) Traduzir(Exception? erro)
    {
        // Corpo grande demais ou malformado: o Kestrel já diz o status.
        if (erro is BadHttpRequestException http)
            return (http.StatusCode, MensagemDoStatus(http.StatusCode));

        // Caractere NUL num texto: o Postgres recusa (22021). É erro de quem enviou.
        if (ErroDoPostgres(erro) is { SqlState: PostgresErrorCodes.CharacterNotInRepertoire })
            return (StatusCodes.Status400BadRequest, "Texto com caractere inválido.");

        return (StatusCodes.Status500InternalServerError, MensagemErroInterno);
    }

    public static string MensagemDoStatus(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "Requisição inválida.",
        StatusCodes.Status401Unauthorized => "Sessão expirada ou inválida. Entre de novo.",
        StatusCodes.Status403Forbidden => "Sem permissão para esta ação.",
        StatusCodes.Status404NotFound => "Recurso não encontrado.",
        StatusCodes.Status405MethodNotAllowed => "Método não permitido para esta rota.",
        StatusCodes.Status413PayloadTooLarge => "Envio grande demais. Tente enviar menos dados por vez.",
        StatusCodes.Status415UnsupportedMediaType => "Formato não suportado. Envie JSON.",
        StatusCodes.Status429TooManyRequests => "Muitas tentativas. Aguarde alguns minutos e tente novamente.",
        >= 500 => MensagemErroInterno,
        _ => $"Erro {status}."
    };

    private static PostgresException? ErroDoPostgres(Exception? erro)
    {
        for (var atual = erro; atual is not null; atual = atual.InnerException)
            if (atual is PostgresException pg) return pg;
        return null;
    }
}

/// <summary>
/// Data sem fuso (ex.: "2026-01-01") vale como UTC, na URL e no corpo (SEG-06, API-02).
/// O Npgsql recusa <see cref="DateTimeKind.Unspecified"/> em timestamptz, e o pedido
/// terminava em 500. Data com fuso continua convertida para UTC, como antes.
/// </summary>
public sealed class DataUtcModelBinderProvider : IModelBinderProvider
{
    private const DateTimeStyles Estilos =
        DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;

    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        if (context.Metadata.UnderlyingOrModelType != typeof(DateTime)) return null;
        var loggerFactory = context.Services.GetRequiredService<ILoggerFactory>();
        return new DateTimeModelBinder(Estilos, loggerFactory);
    }
}

/// <inheritdoc cref="DataUtcModelBinderProvider"/>
public sealed class DataUtcJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var data = reader.GetDateTime();
        return data.Kind switch
        {
            DateTimeKind.Unspecified => DateTime.SpecifyKind(data, DateTimeKind.Utc),
            DateTimeKind.Local => data.ToUniversalTime(),
            _ => data
        };
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        => writer.WriteStringValue(value);
}
