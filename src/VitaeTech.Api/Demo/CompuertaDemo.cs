namespace VitaeTech.Api.Demo;

/// <summary>
/// Separa las peticiones del reinicio: mientras se borra y se vuelve a sembrar, las nuevas esperan, y el reinicio espera a las que ya
/// estaban dentro. Así ninguna ve los datos a medias. Vale para una sola instancia de la API, que es como corre la demo.
/// </summary>
public sealed class CompuertaDemo
{
    private readonly Lock _candado = new();
    private int _dentro;
    private TaskCompletionSource? _abre;
    private TaskCompletionSource? _vacia;

    /// <summary>Cuántas veces se ha cerrado: si cambió durante una petición, la demo se reinició mientras tanto.</summary>
    public int Ciclo { get; private set; }

    public async Task<IDisposable> EntrarAsync(CancellationToken ct)
    {
        while (true)
        {
            Task espera;
            lock (_candado)
            {
                if (_abre is null)
                {
                    _dentro++;
                    return new Paso(Salir);
                }

                espera = _abre.Task;
            }

            await espera.WaitAsync(ct);
        }
    }

    /// <summary>Cierra el paso y espera a que salgan los que están dentro, como máximo <paramref name="espera"/>.</summary>
    public async Task<IDisposable> CerrarAsync(TimeSpan espera, CancellationToken ct)
    {
        Task vacia;
        lock (_candado)
        {
            if (_abre is not null)
            {
                throw new InvalidOperationException("La demo ya se está reiniciando.");
            }

            _abre = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _vacia = new(TaskCreationOptions.RunContinuationsAsynchronously);
            if (_dentro == 0)
            {
                _vacia.SetResult();
            }

            vacia = _vacia.Task;
        }

        try
        {
            await vacia.WaitAsync(espera, ct);
        }
        catch (TimeoutException)
        {
            // Una descarga muy lenta no detiene el reinicio: esa petición termina con el aviso de que la demo se reinició.
        }
        catch
        {
            Abrir();
            throw;
        }

        Ciclo++;
        return new Paso(Abrir);
    }

    private void Salir()
    {
        lock (_candado)
        {
            if (--_dentro == 0)
            {
                _vacia?.TrySetResult();
            }
        }
    }

    private void Abrir()
    {
        lock (_candado)
        {
            _abre?.SetResult();
            _abre = _vacia = null;
        }
    }

    private sealed class Paso(Action alSalir) : IDisposable
    {
        private Action? _alSalir = alSalir;

        public void Dispose() => Interlocked.Exchange(ref _alSalir, null)?.Invoke();
    }
}
