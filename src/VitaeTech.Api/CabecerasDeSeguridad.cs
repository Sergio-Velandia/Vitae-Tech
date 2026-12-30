namespace VitaeTech.Api;

/// <summary>
/// Cabeceras para todas las respuestas, también las de error. Las descargas agregan además su propia CSP. La CSP de la app
/// llega con la publicación (Fase 6), cuando se sepa quién sirve sus archivos.
/// </summary>
public static class CabecerasDeSeguridad
{
    public static IApplicationBuilder UseCabecerasDeSeguridad(this IApplicationBuilder app) =>
        app.Use((http, siguiente) =>
        {
            // Al empezar a responder y no antes: el manejador de errores borra las cabeceras que ya estaban.
            http.Response.OnStarting(() =>
            {
                var cabeceras = http.Response.Headers;
                // El navegador no adivina el tipo: un JSON nunca se interpreta como página o como script.
                cabeceras.XContentTypeOptions = "nosniff";
                // Todo lo de /api puede traer datos personales: no se guarda en el disco ni en un proxy.
                if (http.Request.Path.StartsWithSegments("/api") && !cabeceras.CacheControl.ToString().Contains("no-store", StringComparison.Ordinal))
                {
                    cabeceras.CacheControl = "no-store";
                }

                return Task.CompletedTask;
            });
            return siguiente(http);
        });

    /// <summary>
    /// Una dirección que no existe responde 404, con sesión o sin ella. Sin esto respondería 401 a quien no ha entrado, porque toda ruta pide
    /// sesión salvo que diga lo contrario.
    /// </summary>
    public static IApplicationBuilder UseRutaDesconocida(this IApplicationBuilder app) =>
        app.Use((http, siguiente) =>
        {
            if (http.GetEndpoint() is not null)
            {
                return siguiente(http);
            }

            http.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });
}
