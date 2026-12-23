using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace VitaeTech.Api;

/// <summary>
/// CORS: solo el frontend de <c>App:UrlFrontend</c> puede llamar a la API desde otro origen, con credenciales (la
/// cookie de sesión). En desarrollo no se usa, porque Vite reenvía <c>/api</c> y todo queda en el mismo origen; existe
/// para la Fase 6, cuando el frontend y la API vivan en direcciones distintas.
/// </summary>
public static class PoliticaCors
{
    public const string Nombre = "Frontend";

    public static IServiceCollection AddCorsVitae(this IServiceCollection services)
    {
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<OpcionesApp>>((cors, app) =>
            cors.AddPolicy(Nombre, politica => politica
                .WithOrigins(Origen(app.Value.UrlFrontend))
                .AllowCredentials()
                .WithMethods("GET", "POST", "PUT", "DELETE")
                .WithHeaders("Authorization", "Content-Type")
                // Lo que el frontend necesita leer: el nombre de las descargas, la ruta de lo creado y cuánto esperar
                // tras un 429.
                .WithExposedHeaders("Content-Disposition", "Location", "Retry-After")
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));
        return services;
    }

    /// <summary>El origen (esquema, host y puerto) de una dirección: <c>https://app.ejemplo.com/</c> da <c>https://app.ejemplo.com</c>.</summary>
    public static string Origen(string url) => new Uri(url).GetLeftPart(UriPartial.Authority);
}
