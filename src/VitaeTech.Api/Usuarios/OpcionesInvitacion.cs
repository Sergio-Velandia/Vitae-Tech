using Microsoft.Extensions.Options;

namespace VitaeTech.Api.Usuarios;

/// <summary>Configuración de los enlaces de invitación (sección "Invitaciones").</summary>
public sealed class OpcionesInvitacion
{
    public const string Seccion = "Invitaciones";

    /// <summary>
    /// Dirección del frontend. El enlace queda como {UrlApp}/invitacion#token=…: el token va después del "#", así el
    /// navegador no lo envía al servidor ni lo deja en registros de acceso. Solo Development trae un valor
    /// (localhost); en los demás entornos llega por la variable Invitaciones__UrlApp.
    /// </summary>
    public string UrlApp { get; set; } = string.Empty;

    /// <summary>Horas de vigencia de un enlace, de 1 a 720.</summary>
    public int HorasVigencia { get; set; } = 72;
}

/// <summary>
/// Revisa la configuración al arrancar: si falla, la API no inicia. En Production, un enlace hacia localhost
/// dejaría a los clientes con invitaciones que no abren, así que también se rechaza.
/// </summary>
public sealed class ValidacionOpcionesInvitacion(IHostEnvironment entorno) : IValidateOptions<OpcionesInvitacion>
{
    public ValidateOptionsResult Validate(string? name, OpcionesInvitacion opciones)
    {
        var errores = new List<string>();

        if (string.IsNullOrWhiteSpace(opciones.UrlApp))
        {
            errores.Add("Falta Invitaciones:UrlApp, la dirección del frontend para los enlaces de invitación. "
                + "Defínela con la variable de entorno Invitaciones__UrlApp (por ejemplo, https://app.tudominio.com).");
        }
        else if (!Uri.TryCreate(opciones.UrlApp, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https"))
        {
            errores.Add($"Invitaciones:UrlApp no es una dirección http o https válida: \"{opciones.UrlApp}\". "
                + "Corrige la variable Invitaciones__UrlApp (por ejemplo, https://app.tudominio.com).");
        }
        else if (entorno.IsProduction() && EsLocal(url))
        {
            errores.Add($"Invitaciones:UrlApp apunta a {url.Host} en Production: los enlaces de invitación no abrirían "
                + "en el equipo del cliente. Define Invitaciones__UrlApp con la dirección pública del frontend.");
        }

        if (opciones.HorasVigencia is < 1 or > 720)
        {
            errores.Add($"Invitaciones:HorasVigencia debe estar entre 1 y 720; vale {opciones.HorasVigencia}.");
        }

        return errores.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errores);
    }

    private static bool EsLocal(Uri url) =>
        url.IsLoopback
        || url.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
        || url.Host is "0.0.0.0" or "[::]";
}
