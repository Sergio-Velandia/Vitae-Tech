namespace VitaeTech.Api.Datos.Configuraciones;

internal static class Restricciones
{
    /// <summary>Arma "columna IN ('a', 'b')" a partir de los valores de un enum.</summary>
    public static string ValoresPermitidos<TEnum>(string columna) where TEnum : struct, Enum =>
        $"{columna} IN ({string.Join(", ", ConvertidorEnumSnakeCase<TEnum>.Valores.Select(v => $"'{v}'"))})";
}
