using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace VitaeTech.Api.Datos;

/// <summary>Guarda un enum como texto en snake_case ("persona_natural", "de_baja").</summary>
public sealed class ConvertidorEnumSnakeCase<TEnum>() : ValueConverter<TEnum, string>(
    valor => ATexto(valor),
    texto => DesdeTexto(texto))
    where TEnum : struct, Enum
{
    private static readonly Dictionary<TEnum, string> _aTexto =
        Enum.GetValues<TEnum>().ToDictionary(v => v, v => JsonNamingPolicy.SnakeCaseLower.ConvertName(v.ToString()));

    private static readonly Dictionary<string, TEnum> _desdeTexto =
        _aTexto.ToDictionary(par => par.Value, par => par.Key);

    /// <summary>Valores válidos, para las restricciones CHECK de la base de datos.</summary>
    public static IEnumerable<string> Valores => _aTexto.Values;

    public static string ATexto(TEnum valor) => _aTexto[valor];

    public static TEnum DesdeTexto(string texto) => _desdeTexto[texto];
}
