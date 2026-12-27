using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>
/// Guarda todo lo que la API escribe en sus registros, en el nivel más detallado, mientras una prueba lo pida. Fuera de eso no cuesta nada.
/// </summary>
public sealed class RegistrosDeLaApi : ILoggerProvider
{
    private ConcurrentQueue<string>? _lineas;

    public void Empezar() => _lineas = new();

    public string Terminar() => string.Join('\n', Interlocked.Exchange(ref _lineas, null) ?? []);

    public ILogger CreateLogger(string categoryName) => new Registro(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class Registro(RegistrosDeLaApi dueno, string categoria) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => dueno._lineas is not null;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var valores = state is IEnumerable<KeyValuePair<string, object?>> datos ? string.Join(' ', datos.Select(d => $"{d.Key}={d.Value}")) : "";
            dueno._lineas?.Enqueue($"{logLevel} {categoria} {formatter(state, exception)} {valores} {exception}");
        }
    }
}
