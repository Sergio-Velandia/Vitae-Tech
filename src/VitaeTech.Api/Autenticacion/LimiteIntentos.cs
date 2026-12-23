using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace VitaeTech.Api.Autenticacion;

/// <summary>Configuración del límite de intentos (sección "LimiteIntentos"). Los cupos son por ventana, salvo el de altas.</summary>
public sealed class OpcionesLimiteIntentos
{
    public const string Seccion = "LimiteIntentos";

    /// <summary>Duración de la ventana en segundos.</summary>
    [Range(1, 3600)]
    public int VentanaSegundos { get; set; } = 60;

    /// <summary>Login: intentos por cada pareja correo + IP. Frena a quien prueba claves contra una cuenta.</summary>
    [Range(1, 100_000)]
    public int LoginPorCorreoEIp { get; set; } = 5;

    /// <summary>Login: intentos por IP, sumando todos los correos. Frena a quien prueba muchas cuentas.</summary>
    [Range(1, 100_000)]
    public int LoginPorIp { get; set; } = 30;

    /// <summary>Renovación de sesión por IP. Es tráfico de la propia app, por eso el cupo es más alto.</summary>
    [Range(1, 100_000)]
    public int RenovacionPorIp { get; set; } = 60;

    /// <summary>Aceptar invitación por IP.</summary>
    [Range(1, 100_000)]
    public int InvitacionPorIp { get; set; } = 5;

    /// <summary>Equipos que un cliente puede registrar en una hora. El admin no tiene límite.</summary>
    [Range(1, 100_000)]
    public int AltasPorHora { get; set; } = 20;
}

/// <summary>
/// Frena los intentos de adivinar contraseñas o tokens. Varias personas de una oficina pueden compartir la misma IP
/// pública (NAT), así que el login no se limita solo por IP: un error de clave de una persona no bloquea a las demás.
/// Al pasarse de cualquier cupo: 429 con Retry-After.
/// </summary>
public static class LimiteIntentos
{
    public const string PoliticaRenovacion = "limite-renovacion";
    public const string PoliticaInvitacion = "limite-invitacion";

    private const string Titulo = "Demasiados intentos";

    public static IServiceCollection AddLimiteIntentosVitae(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<OpcionesLimiteIntentos>()
            .Bind(config.GetSection(OpcionesLimiteIntentos.Seccion))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<LimitadorLogin>();
        services.AddSingleton<LimitadorAltas>();

        services.AddRateLimiter(limitador =>
        {
            limitador.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limitador.AddPolicy(PoliticaRenovacion, http => PorIp(http, o => o.RenovacionPorIp));
            limitador.AddPolicy(PoliticaInvitacion, http => PorIp(http, o => o.InvitacionPorIp));
            limitador.OnRejected = (contexto, _) => ResponderRechazoAsync(contexto.HttpContext, contexto.Lease);
        });

        return services;
    }

    /// <summary>
    /// Escribe la respuesta 429 (Retry-After y ProblemDetails). La usan el middleware (renovación, invitación) y el
    /// login, para que las tres rutas respondan igual. El alta de equipos da su propio título y su propio detalle.
    /// </summary>
    public static async ValueTask ResponderRechazoAsync(HttpContext http, RateLimitLease lease, string titulo = Titulo,
        Func<int, string>? detalle = null)
    {
        var segundos = lease.TryGetMetadata(MetadataName.RetryAfter, out var espera)
            ? Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds))
            : http.RequestServices.GetRequiredService<IOptions<OpcionesLimiteIntentos>>().Value.VentanaSegundos;
        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        http.Response.Headers.RetryAfter = segundos.ToString(CultureInfo.InvariantCulture);
        await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = titulo,
                Detail = detalle?.Invoke(segundos) ?? $"Hiciste demasiados intentos seguidos. Espera {segundos} {(segundos == 1 ? "segundo" : "segundos")} y vuelve a intentarlo.",
            },
        });
    }

    /// <summary>Sin IP conocida (por ejemplo, en pruebas) todos comparten un cupo: más estricto, nunca más laxo.</summary>
    public static string Ip(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "sin-ip";

    private static RateLimitPartition<string> PorIp(HttpContext http, Func<OpcionesLimiteIntentos, int> permisos)
    {
        var opciones = http.RequestServices.GetRequiredService<IOptions<OpcionesLimiteIntentos>>().Value;
        var reloj = http.RequestServices.GetRequiredService<TimeProvider>();
        return RateLimitPartition.Get<string>(Ip(http), _ => Ventana(opciones, permisos(opciones), reloj));
    }

    internal static LimitadorVentana Ventana(OpcionesLimiteIntentos opciones, int permisos, TimeProvider reloj) =>
        new(permisos, TimeSpan.FromSeconds(opciones.VentanaSegundos), reloj);
}

/// <summary>
/// Los dos límites del login, encadenados: primero por IP (todos los correos) y luego por correo + IP. Basta con que
/// uno se agote para rechazar. Vive en el controlador y no en el middleware porque necesita el correo del cuerpo.
/// </summary>
public sealed class LimitadorLogin : IDisposable
{
    private readonly PartitionedRateLimiter<(string Ip, string Correo)> _porIp;
    private readonly PartitionedRateLimiter<(string Ip, string Correo)> _porCorreoEIp;
    private readonly PartitionedRateLimiter<(string Ip, string Correo)> _limitador;

    public LimitadorLogin(IOptions<OpcionesLimiteIntentos> opciones, TimeProvider reloj)
    {
        var o = opciones.Value;
        _porIp = PartitionedRateLimiter.Create<(string Ip, string Correo), string>(clave =>
            RateLimitPartition.Get(clave.Ip, _ => LimiteIntentos.Ventana(o, o.LoginPorIp, reloj)));
        _porCorreoEIp = PartitionedRateLimiter.Create<(string Ip, string Correo), string>(clave =>
            RateLimitPartition.Get($"{clave.Correo}|{clave.Ip}", _ => LimiteIntentos.Ventana(o, o.LoginPorCorreoEIp, reloj)));
        _limitador = PartitionedRateLimiter.CreateChained(_porIp, _porCorreoEIp);
    }

    /// <summary>Consume un intento. Si el lease no viene adquirido, hay que responder 429.</summary>
    public RateLimitLease Intentar(string ip, string correoNormalizado) => _limitador.AttemptAcquire((ip, correoNormalizado));

    public void Dispose()
    {
        _limitador.Dispose();
        _porCorreoEIp.Dispose();
        _porIp.Dispose();
    }
}

/// <summary>
/// Cuántos equipos registra un cliente por hora: sin esto, una cuenta podría llenar la cola de revisión del técnico. Es por
/// persona y no por IP. Vive en el controlador para contar solo las altas con datos válidos.
/// </summary>
public sealed class LimitadorAltas(IOptions<OpcionesLimiteIntentos> opciones, TimeProvider reloj) : IDisposable
{
    private readonly int _cupo = opciones.Value.AltasPorHora;
    private readonly PartitionedRateLimiter<Guid> _limitador = PartitionedRateLimiter.Create<Guid, Guid>(usuario =>
        RateLimitPartition.Get(usuario, _ => new LimitadorVentana(opciones.Value.AltasPorHora, TimeSpan.FromHours(1), reloj)));

    /// <summary>Consume un alta. Si el lease no viene adquirido, hay que responder 429.</summary>
    public RateLimitLease Intentar(Guid usuarioId) => _limitador.AttemptAcquire(usuarioId);

    public ValueTask ResponderRechazoAsync(HttpContext http, RateLimitLease lease) =>
        LimiteIntentos.ResponderRechazoAsync(http, lease, "Demasiados registros", segundos =>
        {
            var minutos = (segundos + 59) / 60;
            var equipos = _cupo == 1 ? "1 equipo" : $"{_cupo} equipos";
            return $"Registraste {equipos} en una hora, que es el máximo. Espera {minutos} {(minutos == 1 ? "minuto" : "minutos")} y vuelve a intentarlo.";
        });

    public void Dispose() => _limitador.Dispose();
}
