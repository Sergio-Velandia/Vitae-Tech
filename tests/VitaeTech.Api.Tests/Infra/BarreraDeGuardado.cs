using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>
/// Hace deterministas las pruebas de concurrencia: cuando está armada para un equipo, cada petición que va a guardar
/// cambios de ese equipo espera en la barrera hasta que lleguen todas. Así todas leyeron la misma versión antes de que
/// alguna guarde. Desarmada no hace nada.
/// </summary>
public sealed class BarreraDeGuardado : SaveChangesInterceptor
{
    private static readonly TimeSpan _espera = TimeSpan.FromSeconds(15);

    private readonly Lock _cerrojo = new();
    private Guid? _equipoId;
    private int _faltan;
    private TaskCompletionSource _todasLlegaron = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Retiene a <paramref name="participantes"/> guardados del equipo hasta que lleguen todos.</summary>
    public void Armar(Guid equipoId, int participantes)
    {
        lock (_cerrojo)
        {
            _equipoId = equipoId;
            _faltan = participantes;
            _todasLlegaron = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Task? esperar = null;
        lock (_cerrojo)
        {
            var id = _equipoId;
            if (id is not null && eventData.Context!.ChangeTracker.Entries<Equipo>()
                    .Any(e => e.Entity.Id == id && e.State == EntityState.Modified))
            {
                esperar = _todasLlegaron.Task;
                if (--_faltan == 0)
                {
                    _equipoId = null;
                    _todasLlegaron.SetResult();
                }
            }
        }

        if (esperar is not null)
        {
            await esperar.WaitAsync(_espera, cancellationToken);
        }

        return result;
    }
}
