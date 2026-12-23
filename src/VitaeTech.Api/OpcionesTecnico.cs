using System.Net.Mail;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace VitaeTech.Api;

/// <summary>
/// Datos del técnico que encabezan la orden de servicio y el historial en PDF (sección "App:Tecnico"). En la orden son la
/// otra parte del documento que firma el cliente. Llegan por variables de entorno (App__Tecnico__NombreComercial, App__Tecnico__Telefono,
/// App__Tecnico__Correo y App__Tecnico__Nit); nunca van escritos en el código. Solo Development trae valores, ficticios.
/// </summary>
public sealed class OpcionesTecnico
{
    public const string Seccion = "App:Tecnico";

    /// <summary>Nombre comercial con el que atiende el técnico.</summary>
    public string NombreComercial { get; set; } = string.Empty;

    /// <summary>Teléfono de contacto.</summary>
    public string Telefono { get; set; } = string.Empty;

    /// <summary>Correo de contacto.</summary>
    public string Correo { get; set; } = string.Empty;

    /// <summary>Opcional: NIT o RUT.</summary>
    public string? Nit { get; set; }
}

/// <summary>
/// Revisa los datos del técnico al arrancar: sin ellos la orden de servicio no diría quién presta el servicio, así que
/// la API no inicia. Los mensajes dicen qué variable falta o está mal.
/// </summary>
public sealed partial class ValidacionOpcionesTecnico : IValidateOptions<OpcionesTecnico>
{
    public ValidateOptionsResult Validate(string? name, OpcionesTecnico o)
    {
        var errores = new List<string>();
        Texto(errores, o.NombreComercial, "NombreComercial", "el nombre comercial", 2, 100, "Servicio Técnico Ejemplo");
        Texto(errores, o.Telefono, "Telefono", "el teléfono de contacto", 7, 20, "601 555 0100");
        Texto(errores, o.Correo, "Correo", "el correo de contacto", 6, 254, "contacto@tudominio.com");

        if (!string.IsNullOrWhiteSpace(o.Telefono) && !TelefonoValido().IsMatch(o.Telefono.Trim()))
        {
            errores.Add("App:Tecnico:Telefono solo admite números, espacios, paréntesis, guiones y un + inicial. "
                + "Corrige la variable App__Tecnico__Telefono (por ejemplo, 601 555 0100).");
        }

        if (!string.IsNullOrWhiteSpace(o.Correo) && !MailAddress.TryCreate(o.Correo.Trim(), out _))
        {
            errores.Add($"App:Tecnico:Correo no es un correo válido: \"{o.Correo}\". Corrige la variable App__Tecnico__Correo.");
        }

        if (!string.IsNullOrWhiteSpace(o.Nit) && !NitValido().IsMatch(o.Nit.Trim()))
        {
            errores.Add("App:Tecnico:Nit solo admite números, letras, puntos y guiones, hasta 30 caracteres. "
                + "Corrige la variable App__Tecnico__Nit (por ejemplo, 900123456-7) o déjala vacía.");
        }

        return errores.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errores);
    }

    private static void Texto(List<string> errores, string? valor, string campo, string que, int minimo, int maximo, string ejemplo)
    {
        var largo = valor?.Trim().Length ?? 0;
        if (largo == 0)
        {
            errores.Add($"Falta App:Tecnico:{campo}, {que} que encabeza las órdenes de servicio. "
                + $"Defínelo con la variable App__Tecnico__{campo} (por ejemplo, {ejemplo}).");
        }
        else if (largo < minimo || largo > maximo)
        {
            errores.Add($"App:Tecnico:{campo} debe tener entre {minimo} y {maximo} caracteres. Corrige la variable App__Tecnico__{campo}.");
        }
    }

    [GeneratedRegex(@"^\+?[0-9 ()\-]{7,20}$", RegexOptions.CultureInvariant)]
    private static partial Regex TelefonoValido();

    [GeneratedRegex(@"^[0-9A-Za-z.\-]{1,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex NitValido();
}
