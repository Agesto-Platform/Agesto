using System.Collections;
using System.ComponentModel.DataAnnotations;

namespace MicroERP.Api.Services;

/// <summary>
/// Validação de um registro da Descarga, um por um (API-05, MOB-03). A validação
/// automática do ASP.NET recusava a leva inteira por um campo inválido em um só
/// registro, e nada sincronizava. Aqui o registro inválido é recusado sozinho.
/// </summary>
internal static class ValidacaoDeRegistro
{
    /// <summary>Primeira mensagem de erro do registro e das listas dentro dele, ou nulo se estiver válido.</summary>
    public static string? PrimeiroErro(object? registro)
    {
        if (registro is null) return "Registro vazio.";

        var resultados = new List<ValidationResult>();
        if (!Validator.TryValidateObject(registro, new ValidationContext(registro), resultados, validateAllProperties: true))
            return resultados.Select(r => r.ErrorMessage).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m)) ?? "Registro inválido.";

        // Itens do atendimento: o Validator não desce em listas.
        foreach (var propriedade in registro.GetType().GetProperties())
        {
            if (propriedade.PropertyType == typeof(string) || propriedade.GetIndexParameters().Length > 0) continue;
            if (propriedade.GetValue(registro) is not IEnumerable lista) continue;
            foreach (var item in lista)
            {
                if (item is null) return "Item vazio.";
                if (item.GetType().IsPrimitive || item is string or Guid or decimal) continue;
                if (PrimeiroErro(item) is { } erro) return erro;
            }
        }

        return null;
    }
}
