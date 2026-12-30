using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Informes;
using VitaeTech.Api.Inventario;

namespace VitaeTech.Api.Demo;

/// <summary>Lo que ve un visitante: hasta cuándo dura lo que escriba y cuánto cabe.</summary>
/// <param name="ReiniciadaEn">Cuándo volvió por última vez a los datos de ejemplo. Si cambia, hubo un reinicio.</param>
/// <param name="ReiniciaEn">Cuándo vuelve a pasar.</param>
public sealed record EstadoDemoDto(DateTimeOffset ReiniciadaEn, DateTimeOffset ReiniciaEn);

/// <summary>La etiqueta que se muestra en la entrada: su QR abre un equipo que existe en la demo.</summary>
/// <param name="Codigo">El código VT del equipo.</param>
/// <param name="Svg">La misma etiqueta que se imprime.</param>
public sealed record EtiquetaDemoDto(string Codigo, string Svg);

/// <summary>
/// Todo lo que existe solo en la demo: sus servicios, sus límites y sus rutas. En modo normal <c>Program</c> no llama a nada de esto, así
/// que no hay reinicio en el contenedor de servicios ni rutas <c>/api/demo</c>, que responden 404 como cualquier dirección que no existe.
/// </summary>
public static class ConfiguracionDemo
{
    public const string CodigoBloqueada = "bloqueada_en_demo";
    public const string CodigoCupo = "cupo_de_la_demo";
    public const string CodigoReiniciada = "demo_reiniciada";

    /// <summary>Los equipos de ejemplo que ven los dos papeles, del que más tiene para mostrar al que menos.</summary>
    private static readonly string[] _conEtiqueta = ["VT-TREB0001", "VT-TREB0002", "VT-PATI0001"];

    public static void AddDemo(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<OpcionesDemo>().Bind(config.GetSection(OpcionesDemo.Seccion)).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<CompuertaDemo>();
        services.AddSingleton<EstadoDemo>();
        services.AddSingleton<ReinicioDemo>();
        services.AddHostedService(s => s.GetRequiredService<ReinicioDemo>());
    }

    /// <summary>
    /// Antes de comprobar la sesión: el cupo de peticiones y la compuerta. Una petición que alcanza a cruzarse con el reinicio termina con
    /// un aviso, no con un error.
    /// </summary>
    public static void UseDemo(this WebApplication app)
    {
        var opciones = app.Services.GetRequiredService<IOptions<OpcionesDemo>>().Value;
        var reloj = app.Services.GetRequiredService<TimeProvider>();
        var compuerta = app.Services.GetRequiredService<CompuertaDemo>();
        var peticiones = PartitionedRateLimiter.Create<string, string>(ip =>
            RateLimitPartition.Get(ip, _ => new LimitadorVentana(opciones.PeticionesPorMinuto, TimeSpan.FromMinutes(1), reloj)));
        app.Lifetime.ApplicationStopped.Register(peticiones.Dispose);

        app.Use(async (http, siguiente) =>
        {
            using var turno = peticiones.AttemptAcquire(LimiteIntentos.Ip(http));
            if (!turno.IsAcquired)
            {
                await LimiteIntentos.ResponderRechazoAsync(http, turno, "Demasiadas peticiones", segundos =>
                    $"La demo tiene un límite de peticiones por visitante. Espera {segundos} {(segundos == 1 ? "segundo" : "segundos")} y vuelve a intentarlo.");
                return;
            }

            using var paso = await compuerta.EntrarAsync(http.RequestAborted);
            var ciclo = compuerta.Ciclo;
            try
            {
                await siguiente(http);
            }
            catch (Exception) when (compuerta.Ciclo != ciclo && !http.Response.HasStarted)
            {
                await ResponderAsync(http, StatusCodes.Status401Unauthorized, CodigoReiniciada, "La demo se reinició",
                    "Los datos volvieron al inicio mientras se guardaba. Vuelve a entrar.");
            }
        });
    }

    /// <summary>Después de comprobar la sesión: qué rutas puede usar un visitante y cuántos registros le quedan.</summary>
    public static void UsePermisosDeLaDemo(this WebApplication app)
    {
        var estado = app.Services.GetRequiredService<EstadoDemo>();
        app.Use(async (http, siguiente) =>
        {
            if (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method) || http.GetEndpoint() is not { } ruta)
            {
                await siguiente(http);
                return;
            }

            var permiso = ruta.Metadata.GetMetadata<EnDemoAttribute>()?.Permiso ?? PermisoEnDemo.Bloqueada;
            if (permiso == PermisoEnDemo.Bloqueada)
            {
                await ResponderAsync(http, StatusCodes.Status403Forbidden, CodigoBloqueada, "No disponible en la demo",
                    "En la demo no se suben archivos ni se cambian cuentas, empresas o solicitudes de borrado. Lo demás lo puedes probar.");
                return;
            }

            if (permiso == PermisoEnDemo.SinCupo)
            {
                await siguiente(http);
                return;
            }

            var visitante = LimiteIntentos.Ip(http);
            var ciclo = estado.ReiniciadaEn;
            if (estado.Apartar(visitante) is { } motivo)
            {
                http.Response.Headers.RetryAfter = estado.SegundosParaReinicio.ToString(CultureInfo.InvariantCulture);
                await ResponderAsync(http, StatusCodes.Status429TooManyRequests, CodigoCupo, "Se llenó el cupo de la demo",
                    $"{motivo} La demo se reinicia a las {TextosPdf.Hora(estado.ReiniciaEn)}, hora de Colombia, y vuelve a empezar.");
                return;
            }

            var guardado = false;
            try
            {
                await siguiente(http);
                guardado = http.Response.StatusCode < StatusCodes.Status400BadRequest;
            }
            finally
            {
                if (!guardado)
                {
                    estado.Devolver(visitante, ciclo);
                }
            }
        });
    }

    /// <summary>Las rutas de la demo. Este es el único lugar que las registra.</summary>
    public static void MapDemo(this WebApplication app)
    {
        var demo = app.MapGroup("/api/demo").AllowAnonymous().WithTags("Demo");
        demo.MapGet("", (EstadoDemo estado) => new EstadoDemoDto(estado.ReiniciadaEn, estado.ReiniciaEn));
        demo.MapGet("etiqueta", EtiquetaAsync);
        demo.MapPost("entrada/{perfil}", EntrarAsync).WithMetadata(new EnDemoAttribute(PermisoEnDemo.SinCupo));
    }

    /// <summary>
    /// La etiqueta de un equipo de ejemplo, para verla antes de entrar. Un visitante pudo darlo de baja o pasarlo a otra empresa: entonces va el
    /// siguiente, y si no queda ninguno, 404. El QR siempre abre algo que los dos papeles pueden ver.
    /// </summary>
    private static async Task<IResult> EtiquetaAsync(DbContextOptions<VitaeDbContext> opciones, IOptions<OpcionesApp> app, CancellationToken ct)
    {
        // Todavía no hay sesión. El alcance es el del sistema, dicho de forma explícita, y solo alcanza a estos equipos inventados.
        await using var db = new VitaeDbContext(opciones, ContextoSistema.Instancia);
        var visibles = await db.Equipos.AsNoTracking()
            .Where(e => _conEtiqueta.Contains(e.CodigoQr) && e.Estado == EstadoEquipo.Activo
                && db.Membresias.Any(m => m.EmpresaId == e.EmpresaId && m.Usuario!.Correo == SeedDesarrollo.CorreoClienteDosEmpresas))
            .Select(e => new { e.CodigoQr, e.Serial, e.CodigoInterno })
            .ToListAsync(ct);
        return visibles.MinBy(e => Array.IndexOf(_conEtiqueta, e.CodigoQr)) is { } equipo
            ? Results.Ok(new EtiquetaDemoDto(equipo.CodigoQr, EtiquetaActivo.Generar(app.Value.UrlFrontend, equipo.CodigoQr, equipo.Serial, equipo.CodigoInterno)))
            : Results.Problem(title: "Sin etiqueta de ejemplo", detail: "Los equipos de ejemplo cambiaron. Vuelven con el próximo reinicio.", statusCode: StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Entra como una de las personas de ejemplo, sin que el visitante escriba ni vea una contraseña. Por dentro es un inicio de sesión
    /// normal, con la contraseña al azar de este reinicio: la autenticación no tiene ningún camino que se la salte.
    /// </summary>
    private static async Task<IResult> EntrarAsync(string perfil, EstadoDemo estado, ServicioAutenticacion auth, HttpResponse respuesta, CancellationToken ct)
    {
        var correo = perfil switch
        {
            "tecnico" => SeedDesarrollo.CorreoAdmin,
            "cliente" => SeedDesarrollo.CorreoClienteDosEmpresas,
            _ => null,
        };
        if (correo is null || await auth.IniciarSesionAsync(correo, estado.Contrasena, ct) is not { } sesion)
        {
            return Results.Problem(title: "Esa entrada no existe", detail: "En la demo se entra como técnico o como cliente.", statusCode: StatusCodes.Status404NotFound);
        }

        CookieSesion.Escribir(respuesta, sesion.RefreshToken, sesion.Respuesta.RefreshExpiraEn);
        return Results.Ok(sesion.Respuesta);
    }

    private static async Task ResponderAsync(HttpContext http, int codigoHttp, string codigo, string titulo, string detalle)
    {
        http.Response.StatusCode = codigoHttp;
        await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails { Status = codigoHttp, Title = titulo, Detail = detalle, Extensions = { ["codigo"] = codigo } },
        });
    }
}
