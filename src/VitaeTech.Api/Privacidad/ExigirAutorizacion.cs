using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VitaeTech.Api.Privacidad;

/// <summary>
/// Esta ruta responde aunque a la persona le falte autorizar el tratamiento de sus datos. Son muy pocas: saber quién es y autorizar.
/// Todas las demás que piden sesión responden 403, también las que se agreguen después.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SirveSinAutorizacionAttribute : Attribute;

/// <summary>Un cliente que no ha autorizado el tratamiento de sus datos no recibe nada: no basta con taparle la pantalla.</summary>
public static class ExigirAutorizacion
{
    /// <summary>En <c>codigo</c> del 403: la app lo usa para mostrar el aviso.</summary>
    public const string Codigo = "autorizacion_pendiente";

    private static readonly object _clave = new();

    /// <summary>Lo deja anotado la validación del token, que ya consulta a la persona en cada petición.</summary>
    public static void AnotarPendiente(HttpContext http, bool pendiente) => http.Items[_clave] = pendiente;

    public static bool EstaPendiente(HttpContext http) => http.Items[_clave] is true;

    /// <summary>Va después de la autorización por rol: así una ruta del técnico responde a un cliente lo mismo de siempre.</summary>
    public static IApplicationBuilder UseExigirAutorizacion(this IApplicationBuilder app) => app.Use(async (http, siguiente) =>
    {
        var ruta = http.GetEndpoint();
        if (!EstaPendiente(http) || ruta is null || ruta.Metadata.GetMetadata<IAllowAnonymous>() is not null
            || ruta.Metadata.GetMetadata<SirveSinAutorizacionAttribute>() is not null)
        {
            await siguiente(http);
            return;
        }

        http.Response.StatusCode = StatusCodes.Status403Forbidden;
        await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Falta tu autorización",
                Detail = "Para seguir, lee el aviso de privacidad y autoriza el uso de tus datos personales.",
                Extensions = { ["codigo"] = Codigo },
            },
        });
    });
}
