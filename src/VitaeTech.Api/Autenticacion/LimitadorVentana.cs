using System.Diagnostics.CodeAnalysis;
using System.Threading.RateLimiting;

namespace VitaeTech.Api.Autenticacion;

/// <summary>
/// Un cupo por ventana de tiempo, que empieza con el primer uso. Hace lo mismo que <see cref="FixedWindowRateLimiter"/>, pero
/// dice cuánto falta de verdad: el de .NET responde siempre la ventana completa, aunque ya casi termine.
/// </summary>
public sealed class LimitadorVentana(int permisos, TimeSpan ventana, TimeProvider reloj) : RateLimiter
{
    private readonly Lock _candado = new();
    private long _inicio = reloj.GetTimestamp();
    private int _usados;

    /// <summary>Tiempo sin uso desde que terminó la ventana: con esto se descarta el cupo de quien ya no vuelve.</summary>
    public override TimeSpan? IdleDuration
    {
        get
        {
            lock (_candado)
            {
                var resto = reloj.GetElapsedTime(_inicio) - ventana;
                return _usados == 0 ? reloj.GetElapsedTime(_inicio) : resto > TimeSpan.Zero ? resto : null;
            }
        }
    }

    public override RateLimiterStatistics? GetStatistics() => null;

    protected override RateLimitLease AttemptAcquireCore(int permitCount)
    {
        lock (_candado)
        {
            var transcurrido = reloj.GetElapsedTime(_inicio);
            if (_usados == 0 || transcurrido >= ventana)
            {
                _inicio = reloj.GetTimestamp();
                _usados = 0;
                transcurrido = TimeSpan.Zero;
            }

            if (_usados + permitCount > permisos)
            {
                return new Turno(ventana - transcurrido);
            }

            _usados += permitCount;
            return new Turno(null);
        }
    }

    /// <summary>No hay cola: quien se pasa del cupo recibe la negativa de una vez.</summary>
    protected override ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken cancellationToken) =>
        ValueTask.FromResult(AttemptAcquireCore(permitCount));

    private sealed class Turno(TimeSpan? espera) : RateLimitLease
    {
        public override bool IsAcquired => espera is null;

        public override IEnumerable<string> MetadataNames => espera is null ? [] : [MetadataName.RetryAfter.Name];

        public override bool TryGetMetadata(string metadataName, [NotNullWhen(true)] out object? metadata)
        {
            metadata = metadataName == MetadataName.RetryAfter.Name ? espera : null;
            return metadata is not null;
        }
    }
}
