using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace VitaeTech.Api.Demo;

/// <summary>Lo que dura de un reinicio al siguiente: la hora, los cupos y las contraseñas al azar de las personas de ejemplo.</summary>
public sealed class EstadoDemo(IOptions<OpcionesDemo> opciones, TimeProvider reloj)
{
    private readonly Lock _candado = new();
    private readonly Dictionary<string, int> _porVisitante = [];
    private int _total;

    public DateTimeOffset ReiniciadaEn { get; private set; }
    public DateTimeOffset ReiniciaEn { get; private set; }

    /// <summary>
    /// La contraseña de todas las personas de la demo. Nace en cada reinicio, no sale de este proceso y nadie la conoce: la entrada la usa
    /// para iniciar sesión por el camino de siempre.
    /// </summary>
    public string Contrasena { get; private set; } = NuevaContrasena();

    public static string NuevaContrasena() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public void Empezar(DateTimeOffset reiniciadaEn, string contrasena)
    {
        lock (_candado)
        {
            ReiniciadaEn = reiniciadaEn;
            ReiniciaEn = reiniciadaEn.AddMinutes(opciones.Value.MinutosEntreReinicios);
            Contrasena = contrasena;
            _porVisitante.Clear();
            _total = 0;
        }
    }

    /// <summary>El reinicio falló y los datos siguen como estaban: se vuelve a intentar a esta hora.</summary>
    public void Aplazar(TimeSpan espera) => ReiniciaEn = reloj.GetUtcNow() + espera;

    public int SegundosParaReinicio => Math.Max(1, (int)Math.Ceiling((ReiniciaEn - reloj.GetUtcNow()).TotalSeconds));

    /// <summary>Aparta un registro del cupo. Si ya no hay, dice por qué.</summary>
    public string? Apartar(string visitante)
    {
        lock (_candado)
        {
            var suyos = _porVisitante.GetValueOrDefault(visitante);
            if (suyos >= opciones.Value.RegistrosPorVisitante)
            {
                return $"Ya hiciste {suyos} registros, el máximo de cada visitante.";
            }

            if (_total >= opciones.Value.RegistrosPorReinicio)
            {
                return "Entre todos los visitantes ya se llenó el cupo de registros.";
            }

            _porVisitante[visitante] = suyos + 1;
            _total++;
            return null;
        }
    }

    /// <summary>Lo que no se llegó a guardar no gasta cupo.</summary>
    public void Devolver(string visitante, DateTimeOffset ciclo)
    {
        lock (_candado)
        {
            if (ciclo == ReiniciadaEn && _porVisitante.GetValueOrDefault(visitante) > 0)
            {
                _porVisitante[visitante]--;
                _total--;
            }
        }
    }
}
