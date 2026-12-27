using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Privacidad;

/// <summary>
/// Busca y borra datos personales. Escribe SQL directo porque recorre todas las tablas del historial, también las que ningún cliente ve:
/// solo lo usa <see cref="SupresionesController"/>, que es solo del técnico. El fragmento va siempre como parámetro.
/// </summary>
public sealed class ServicioSupresiones(VitaeDbContext db, TimeProvider reloj)
{
    /// <summary>Más coincidencias que estas no se revisan bien de una vez: se tachan y se vuelve a buscar.</summary>
    public const int MaximoCoincidencias = 200;

    private static readonly Lazy<byte[]> _archivoBorrado = new(() =>
    {
        using var recurso = Assembly.GetExecutingAssembly().GetManifestResourceStream("VitaeTech.Api.Privacidad.archivo-borrado.png")!;
        using var memoria = new MemoryStream();
        recurso.CopyTo(memoria);
        return memoria.ToArray();
    });

    /// <summary>La imagen que queda en lugar de un archivo borrado. Su huella está también en el trigger.</summary>
    public static byte[] ArchivoBorrado => _archivoBorrado.Value;

    public static readonly byte[] HuellaArchivoBorrado = SHA256.HashData(ArchivoBorrado);

    /// <summary>Quince días hábiles después, sin descontar festivos: nunca da una fecha posterior a la legal.</summary>
    public static DateOnly LimiteDesde(DateOnly solicitada)
    {
        var limite = solicitada;
        for (var habiles = 0; habiles < 15;)
        {
            limite = limite.AddDays(1);
            habiles += limite.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 0 : 1;
        }

        return limite;
    }

    /// <summary>Si el fragmento sirve para buscar: al menos 3 caracteres, con alguna letra o número.</summary>
    public async Task<bool> SePuedeBuscarAsync(string fragmento, CancellationToken ct) =>
        (await db.Database.SqlQueryRaw<bool>("SELECT vitae_patron(@fragmento) IS NOT NULL AS \"Value\"", Texto(fragmento)).ToListAsync(ct))[0];

    /// <summary>Si el texto contiene el fragmento, con las mismas reglas del tachado.</summary>
    public async Task<bool> ContieneAsync(string texto, string fragmento, CancellationToken ct) =>
        (await db.Database.SqlQueryRaw<bool>("SELECT COALESCE(normalize(@texto, NFC) ~* vitae_patron(@fragmento), false) AS \"Value\"",
            new NpgsqlParameter("texto", NpgsqlDbType.Text) { Value = texto }, Texto(fragmento)).ToListAsync(ct))[0];

    /// <summary>Si el motivo nombra a la dueña de la cuenta: su correo, o una palabra de su nombre que no sea "de" o "los".</summary>
    public async Task<bool> NombraALaCuentaAsync(string motivo, Usuario cuenta, CancellationToken ct)
    {
        string[] comunes = ["del", "las", "los", "san", "santa"];
        var palabras = cuenta.Nombre.Split([' ', '-', ',', '(', ')'], StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p.Length >= 3 && !comunes.Contains(p, StringComparer.OrdinalIgnoreCase));
        foreach (var dato in palabras.Append(cuenta.Correo))
        {
            if (await ContieneAsync(motivo, dato, ct))
            {
                return true;
            }
        }

        return false;
    }

    public async Task<IReadOnlyList<CoincidenciaDto>> BuscarAsync(string fragmento, CancellationToken ct)
    {
        var filas = await db.Database.SqlQueryRaw<Fila>(CamposConTexto.SqlBuscar, Texto(fragmento),
            new NpgsqlParameter("limite", MaximoCoincidencias)).ToListAsync(ct);
        return [.. filas.Select(f =>
        {
            var campo = CamposConTexto.Todos[f.Orden];
            var (antes, despues) = Legible(f.Antes, f.Despues);
            return new CoincidenciaDto(campo.Tabla, f.RegistroId, campo.Columna, campo.Nombre, antes, despues, f.CodigoQr, f.Equipo, f.TipoEvento,
                f.Fecha, f.Empresa);
        })];
    }

    /// <summary>Las cuentas de clientes cuyo nombre o correo contiene el fragmento.</summary>
    public Task<List<CuentaCoincidenteDto>> CuentasAsync(string fragmento, CancellationToken ct) =>
        db.Database.SqlQueryRaw<CuentaCoincidenteDto>("""
            SELECT id, nombre, correo FROM usuario
             WHERE rol = 'cliente' AND datos_borrados_en IS NULL AND normalize(nombre || ' ' || correo, NFC) ~* vitae_patron(@fragmento)
             ORDER BY nombre, id LIMIT 20
            """, Texto(fragmento)).ToListAsync(ct);

    /// <summary>
    /// Tacha el fragmento en cada registro elegido, o en ninguno. Devuelve false si alguno ya no lo tiene: alguien lo cambió desde la
    /// búsqueda.
    /// </summary>
    public async Task<bool> TacharAsync(Guid supresionId, Guid autorId, string fragmento, IReadOnlyCollection<RegistroElegido> registros,
        CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await AbrirAsync(supresionId, autorId, fragmento, ct);
        foreach (var grupo in registros.Distinct().GroupBy(r => (r.Tabla, r.Campo)))
        {
            var campo = CamposConTexto.Todos.Single(c => c.Tabla == grupo.Key.Tabla && c.Columna == grupo.Key.Campo);
            var ids = grupo.Select(r => r.RegistroId).ToArray();
            var tachados = await db.Database.ExecuteSqlRawAsync(CamposConTexto.SqlTachar(campo), [Texto(fragmento), Ids(ids)], ct);
            if (tachados != ids.Length)
            {
                return false;
            }

            await db.Database.ExecuteSqlRawAsync(CamposConTexto.SqlTocarEquipos(campo), [Ids(ids)], ct);
        }

        await transaccion.CommitAsync(ct);
        return true;
    }

    /// <summary>Reemplaza el archivo completo por la imagen que dice que se borró. El anterior no queda en ninguna parte.</summary>
    public async Task BorrarArchivoAsync(Guid supresionId, Guid autorId, Guid adjuntoId, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await AbrirAsync(supresionId, autorId, string.Empty, ct);
        var contenido = ArchivoBorrado;
        await db.Adjuntos.Where(a => a.Id == adjuntoId).ExecuteUpdateAsync(s => s
            .SetProperty(a => a.Contenido, contenido)
            .SetProperty(a => a.Sha256, HuellaArchivoBorrado)
            .SetProperty(a => a.TipoContenido, Adjunto.Png)
            .SetProperty(a => a.Codificacion, (string?)null)
            .SetProperty(a => a.TamanoOriginal, contenido.Length)
            .SetProperty(a => a.TamanoGuardado, contenido.Length), ct);
        await transaccion.CommitAsync(ct);
    }

    /// <summary>
    /// Deja la cuenta sin ningún dato y sin acceso. Los eventos que registró no cambian: siguen siendo suyos, con el nombre "Persona
    /// eliminada". Se conserva la constancia de que autorizó.
    /// </summary>
    public async Task BorrarCuentaAsync(Guid supresionId, Guid autorId, Guid usuarioId, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await db.Supresiones.Where(s => s.Id == supresionId).ExecuteUpdateAsync(s => s.SetProperty(x => x.UsuarioId, usuarioId), ct);
        await AbrirAsync(supresionId, autorId, string.Empty, ct);
        var ahora = reloj.GetUtcNow();
        var correo = Usuario.CorreoBorrado(usuarioId);
        // Primero la cuenta: su fila queda bloqueada y nadie puede entrar ni invitarla mientras se borra lo demás.
        await db.Usuarios.Where(u => u.Id == usuarioId).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.Nombre, Usuario.NombreBorrado)
            .SetProperty(u => u.Correo, correo)
            .SetProperty(u => u.HashContrasena, string.Empty)
            .SetProperty(u => u.Activo, false)
            .SetProperty(u => u.DatosBorradosEn, ahora), ct);
        await db.RefreshTokens.Where(t => t.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);
        await db.Invitaciones.Where(i => i.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);
        await db.Membresias.Where(m => m.UsuarioId == usuarioId).ExecuteDeleteAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    /// <summary>
    /// Le dice a la base, solo para esta transacción, con qué solicitud se borra, quién y qué fragmento. Van como parámetros: los triggers
    /// los leen de ahí y nunca del texto de un comando.
    /// </summary>
    private Task<int> AbrirAsync(Guid supresionId, Guid autorId, string fragmento, CancellationToken ct) =>
        db.Database.ExecuteSqlRawAsync(
            "SELECT set_config('vitae.supresion', @supresion, true), set_config('vitae.autor', @autor, true), set_config('vitae.fragmento', @fragmento, true)",
            [new NpgsqlParameter("supresion", supresionId.ToString()), new NpgsqlParameter("autor", autorId.ToString()), Texto(fragmento)], ct);

    private static NpgsqlParameter Texto(string fragmento) => new("fragmento", NpgsqlDbType.Text) { Value = fragmento };

    private static NpgsqlParameter Ids(Guid[] ids) => new("ids", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = ids };

    /// <summary>De una versión guardada, solo los valores que cambian, cada uno con su nombre.</summary>
    private static (string Antes, string Despues) Legible(string antes, string despues)
    {
        using var viejo = JsonDocument.Parse(antes);
        using var nuevo = JsonDocument.Parse(despues);
        if (viejo.RootElement.ValueKind == JsonValueKind.String)
        {
            return (viejo.RootElement.GetString()!, nuevo.RootElement.GetString()!);
        }

        var cambios = Diferencias(string.Empty, viejo.RootElement, nuevo.RootElement).ToList();
        return (string.Join('\n', cambios.Select(c => c.Antes)), string.Join('\n', cambios.Select(c => c.Despues)));
    }

    private static IEnumerable<(string Antes, string Despues)> Diferencias(string clave, JsonElement viejo, JsonElement nuevo) => viejo.ValueKind switch
    {
        JsonValueKind.Object => viejo.EnumerateObject().SelectMany(p => Diferencias(p.Name, p.Value, nuevo.GetProperty(p.Name))),
        JsonValueKind.Array => viejo.EnumerateArray().Zip(nuevo.EnumerateArray()).SelectMany(p => Diferencias(clave, p.First, p.Second)),
        JsonValueKind.String when viejo.GetString() != nuevo.GetString() => [($"{clave}: {viejo.GetString()}", $"{clave}: {nuevo.GetString()}")],
        _ => [],
    };

    private sealed record Fila(int Orden, Guid RegistroId, string Antes, string Despues, string? CodigoQr, string? Equipo, string? TipoEvento,
        DateTimeOffset? Fecha, string? Empresa);
}
