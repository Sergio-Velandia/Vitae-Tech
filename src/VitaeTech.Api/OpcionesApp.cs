using Microsoft.Extensions.Options;

namespace VitaeTech.Api;

/// <summary>Configuración general de la aplicación (sección "App").</summary>
public sealed class OpcionesApp
{
    public const string Seccion = "App";

    /// <summary>
    /// Dirección del frontend. La usan los enlaces de invitación ({UrlFrontend}/invitacion#token=…) y el QR de la
    /// etiqueta de activo ({UrlFrontend}/equipos/{código}). Solo Development trae un valor (localhost); en los demás
    /// entornos llega por la variable App__UrlFrontend.
    /// </summary>
    public string UrlFrontend { get; set; } = string.Empty;
}

/// <summary>
/// Revisa la configuración al arrancar: si falla, la API no inicia. En Production, una dirección hacia localhost
/// dejaría a los clientes con enlaces y QR que no abren, así que también se rechaza.
/// </summary>
public sealed class ValidacionOpcionesApp(IHostEnvironment entorno) : IValidateOptions<OpcionesApp>
{
    public ValidateOptionsResult Validate(string? name, OpcionesApp opciones)
    {
        if (string.IsNullOrWhiteSpace(opciones.UrlFrontend))
        {
            return ValidateOptionsResult.Fail("Falta App:UrlFrontend, la dirección del frontend para los enlaces de invitación "
                + "y el QR de las etiquetas. Defínela con la variable de entorno App__UrlFrontend (por ejemplo, https://app.tudominio.com).");
        }

        if (!Uri.TryCreate(opciones.UrlFrontend, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https"))
        {
            return ValidateOptionsResult.Fail($"App:UrlFrontend no es una dirección http o https válida: \"{opciones.UrlFrontend}\". "
                + "Corrige la variable App__UrlFrontend (por ejemplo, https://app.tudominio.com).");
        }

        if (entorno.IsProduction() && EsLocal(url))
        {
            return ValidateOptionsResult.Fail($"App:UrlFrontend apunta a {url.Host} en Production: los enlaces de invitación y "
                + "el QR de las etiquetas no abrirían en el equipo del cliente. Define App__UrlFrontend con la dirección pública del frontend.");
        }

        return ValidateOptionsResult.Success;
    }

    private static bool EsLocal(Uri url) =>
        url.IsLoopback
        || url.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
        || url.Host is "0.0.0.0" or "[::]";
}
