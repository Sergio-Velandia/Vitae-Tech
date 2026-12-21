using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>Cuenta los comandos que leen de la base. Las pruebas de la colección corren una a la vez: no se mezclan.</summary>
public sealed class ContadorDeComandos : DbCommandInterceptor
{
    private int _total;

    /// <summary>Los comandos que ejecuta la API mientras corre <paramref name="accion"/>.</summary>
    public async Task<int> ContarAsync(Func<Task> accion)
    {
        var antes = Volatile.Read(ref _total);
        await accion();
        return Volatile.Read(ref _total) - antes;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _total);
        return ValueTask.FromResult(result);
    }
}
