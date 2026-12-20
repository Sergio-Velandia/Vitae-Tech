using System.Globalization;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Datos.Configuraciones;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Historial;

/// <summary>
/// Valida y aplica el valor nuevo de un campo de la ficha cuando un cambio de componente lo toca. Los límites son los
/// mismos de <c>DatosFicha</c>. "Asignado a" no está entre los campos: es un dato personal y se corrige aparte.
/// </summary>
internal static class CamposFicha
{
    /// <summary>Mensaje de error si <paramref name="valor"/> no sirve para <paramref name="campo"/>; null si sirve.</summary>
    public static string? Validar(CampoFicha campo, string valor)
    {
        var texto = valor.Trim();
        return campo switch
        {
            CampoFicha.RamGb => int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var ram) && ram is >= 1 and <= 4096
                ? null : "La RAM va en GB, como número entero de 1 a 4096.",
            CampoFicha.AlmacenamientoGb => int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var gb) && gb is >= 1 and <= 1_000_000
                ? null : "El almacenamiento va en GB, como número entero de 1 a 1 000 000.",
            CampoFicha.AlmacenamientoTipo => ConvertidorEnumSnakeCase<TipoAlmacenamiento>.Valores.Contains(texto)
                ? null : $"El tipo de almacenamiento debe ser uno de: {string.Join(", ", ConvertidorEnumSnakeCase<TipoAlmacenamiento>.Valores)}.",
            CampoFicha.Perifericos or CampoFicha.SoftwarePrincipal => texto.Length is >= 1 and <= LimitesFicha.Largo
                ? null : $"El valor debe tener entre 1 y {LimitesFicha.Largo} caracteres.",
            _ => texto.Length is >= 1 and <= LimitesFicha.Corto
                ? null : $"El valor debe tener entre 1 y {LimitesFicha.Corto} caracteres.",
        };
    }

    /// <summary>Aplica un valor ya validado con <see cref="Validar"/>.</summary>
    public static void Aplicar(FichaTecnica ficha, CampoFicha campo, string valor)
    {
        var texto = valor.Trim();
        switch (campo)
        {
            case CampoFicha.Procesador: ficha.Procesador = texto; break;
            case CampoFicha.RamGb: ficha.RamGb = int.Parse(texto, CultureInfo.InvariantCulture); break;
            case CampoFicha.AlmacenamientoTipo: ficha.AlmacenamientoTipo = ConvertidorEnumSnakeCase<TipoAlmacenamiento>.DesdeTexto(texto); break;
            case CampoFicha.AlmacenamientoGb: ficha.AlmacenamientoGb = int.Parse(texto, CultureInfo.InvariantCulture); break;
            case CampoFicha.SistemaOperativo: ficha.SistemaOperativo = texto; break;
            case CampoFicha.VersionSo: ficha.VersionSo = texto; break;
            case CampoFicha.PlacaBase: ficha.PlacaBase = texto; break;
            case CampoFicha.Grafica: ficha.Grafica = texto; break;
            case CampoFicha.Fuente: ficha.Fuente = texto; break;
            case CampoFicha.Red: ficha.Red = texto; break;
            case CampoFicha.Perifericos: ficha.Perifericos = texto; break;
            case CampoFicha.SoftwarePrincipal: ficha.SoftwarePrincipal = texto; break;
            case CampoFicha.Antivirus: ficha.Antivirus = texto; break;
            default: throw new ArgumentOutOfRangeException(nameof(campo), campo, "Campo de la ficha sin manejar.");
        }
    }
}
