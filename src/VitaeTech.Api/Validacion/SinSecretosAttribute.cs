using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace VitaeTech.Api.Validacion;

/// <summary>
/// Rechaza textos que parezcan una clave de licencia o una contraseña. Vitae Tech nunca guarda claves ni contraseñas:
/// de las licencias solo se registra si están al día.
/// </summary>
/// <remarks>
/// Detecta dos cosas:
/// <list type="bullet">
/// <item>Claves de producto: cuatro o más grupos de 4 a 6 letras o números separados por guiones
/// (por ejemplo, el formato de cinco grupos de cinco).</item>
/// <item>Una etiqueta de clave seguida de ":" o "=": contraseña, clave, password, pwd, pin, pass.</item>
/// </list>
/// Un serial común (pocos grupos) o un nombre como "Office 2021" no coinciden.
/// </remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed partial class SinSecretosAttribute : ValidationAttribute
{
    public const string Mensaje =
        "Parece una clave de licencia o una contraseña. Vitae Tech no guarda claves ni contraseñas: quita ese dato.";

    public SinSecretosAttribute() : base(Mensaje)
    {
    }

    public override bool IsValid(object? value) => value is not string texto || !PareceSecreto(texto);

    public static bool PareceSecreto(string texto) => ClaveDeProducto().IsMatch(texto) || EtiquetaDeClave().IsMatch(texto);

    [GeneratedRegex(@"(?<![A-Za-z0-9])[A-Za-z0-9]{4,6}(?:-[A-Za-z0-9]{4,6}){3,}(?![A-Za-z0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex ClaveDeProducto();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])(contrase(?:ñ|n)a|clave|password|passwd|pwd|pin|pass)\s*[:=]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EtiquetaDeClave();
}
