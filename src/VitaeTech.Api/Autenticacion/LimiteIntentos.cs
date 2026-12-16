using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace VitaeTech.Api.Autenticacion;

/// <summary>Configuración del límite de intentos (sección "LimiteIntentos").</summary>
public sealed class OpcionesLimiteIntentos
{
    public const string Seccion = "LimiteIntentos";

    /// <summary>Peticiones permitidas por IP en cada ruta limitada, dentro de cada ventana.</summary>
    [Range(1, 100_000)]
    public int PermisosPorVentana { get; set; } = 5;

    /// <summary>Duración de la ventana en segundos.</summary>
    [Range(1, 3600)]
    public int VentanaSegundos { get; set; } = 60;
}

/// <summary>
/// Frena los intentos de adivinar contraseñas o tokens: login, renovación de sesión y aceptar invitación. Cada IP
/// tiene su propio cupo en cada una de esas rutas (5 por minuto por defecto). Al pasarse, 429 con Retry-After.
/// </summary>
public static class LimiteIntentos
{
    public const string Politica = "limite-intentos";

    public static IServiceCollection AddLimiteIntentosVitae(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<OpcionesLimiteIntentos>()
            .Bind(config.GetSection(OpcionesLimiteIntentos.Seccion))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddRateLimiter(limitador =>
        {
            limitador.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limitador.AddPolicy(Politica, http =>
            {
                var opciones = http.RequestServices.GetRequiredService<IOptions<OpcionesLimiteIntentos>>().Value;
                // Sin IP conocida (por ejemplo, en pruebas) todos comparten un cupo: más estricto, nunca más laxo.
                var ip = http.Connection.RemoteIpAddress?.ToString() ?? "sin-ip";
                var ruta = http.Request.Path.Value?.ToLowerInvariant() ?? string.Empty;
                return RateLimitPartition.GetFixedWindowLimiter($"{ruta}|{ip}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = opciones.PermisosPorVentana,
                    Window = TimeSpan.FromSeconds(opciones.VentanaSegundos),
                    QueueLimit = 0,
                });
            });
            limitador.OnRejected = ResponderAsync;
        });

        return services;
    }

    private static async ValueTask ResponderAsync(OnRejectedContext contexto, CancellationToken ct)
    {
        var http = contexto.HttpContext;
        var segundos = contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera)
            ? Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds))
            : http.RequestServices.GetRequiredService<IOptions<OpcionesLimiteIntentos>>().Value.VentanaSegundos;

        http.Response.Headers.RetryAfter = segundos.ToString(CultureInfo.InvariantCulture);
        await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Demasiados intentos",
                Detail = $"Hiciste demasiados intentos seguidos. Espera {segundos} segundos y vuelve a intentarlo.",
            },
        });
    }
}
