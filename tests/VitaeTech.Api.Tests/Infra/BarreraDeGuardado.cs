using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>
/// Hace deterministas las pruebas de concurrencia: cuando está armada, cada petición que llega al punto elegido espera
/// en la barrera hasta que lleguen todas. Así todas leyeron el mismo estado antes de que alguna escriba.
/// Hay dos puntos posibles: el SaveChanges que modifica un equipo, o un comando SQL. Desarmada no hace nada.
/// </summary>
public sealed class BarreraDeGuardado : ISaveChangesInterceptor, IDbCommandInterceptor
{
    private static readonly TimeSpan _espera = TimeSpan.FromSeconds(15);

    private readonly Lock _cerrojo = new();
    private Guid? _equipoId;
    private Func<string, bool>? _comando;
    private int _faltan;
    private TaskCompletionSource _todasLlegaron = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Retiene a <paramref name="participantes"/> SaveChanges que modifican el equipo hasta que lleguen todos.</summary>
    public void Armar(Guid equipoId, int participantes) => Armar(equipoId, null, participantes);

    /// <summary>Retiene a <paramref name="participantes"/> comandos SQL que cumplen la condición hasta que lleguen todos.</summary>
    public void ArmarParaComando(Func<string, bool> condicion, int participantes) => Armar(null, condicion, participantes);

    public async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await EsperarSiAplicaAsync(() => _equipoId is { } id && eventData.Context!.ChangeTracker.Entries<Equipo>()
            .Any(e => e.Entity.Id == id && e.State == EntityState.Modified), cancellationToken);
        return result;
    }

    public async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await EsperarSiAplicaAsync(() => _comando?.Invoke(command.CommandText) == true, cancellationToken);
        return result;
    }

    public async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        await EsperarSiAplicaAsync(() => _comando?.Invoke(command.CommandText) == true, cancellationToken);
        return result;
    }

    private void Armar(Guid? equipoId, Func<string, bool>? comando, int participantes)
    {
        lock (_cerrojo)
        {
            _equipoId = equipoId;
            _comando = comando;
            _faltan = participantes;
            _todasLlegaron = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    private async Task EsperarSiAplicaAsync(Func<bool> aplica, CancellationToken cancellationToken)
    {
        Task? esperar = null;
        lock (_cerrojo)
        {
            if (_faltan > 0 && aplica())
            {
                esperar = _todasLlegaron.Task;
                if (--_faltan == 0)
                {
                    _equipoId = null;
                    _comando = null;
                    _todasLlegaron.SetResult();
                }
            }
        }

        if (esperar is not null)
        {
            await esperar.WaitAsync(_espera, cancellationToken);
        }
    }
}
