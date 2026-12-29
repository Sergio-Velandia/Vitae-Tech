using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Datos.Configuraciones;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Privacidad;

namespace VitaeTech.Api.Demo;

/// <summary>
/// Vuelve la demo a los datos de ejemplo, al arrancar y cada cierto tiempo. <b>Borra todo lo que haya en su base.</b>
/// <para>
/// No es una ruta: nadie la puede llamar. Y para borrar tienen que cumplirse las cinco a la vez: el modo demo está activado, no hay una base
/// real configurada, el nombre de la base termina en "_demo", la base tiene la marca (que solo se puede poner estando vacía) y
/// PostgreSQL la ve al vaciar las tablas. Se comprueban antes de migrar y otra vez dentro de la transacción que borra.
/// </para>
/// </summary>
public sealed class ReinicioDemo(IServiceScopeFactory ambitos, CompuertaDemo compuerta, EstadoDemo estado, PublicadorAvisos avisos,
    TimeProvider reloj, ILogger<ReinicioDemo> log) : BackgroundService
{
    private static readonly TimeSpan _esperaMaxima = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan _otroIntento = TimeSpan.FromMinutes(1);

    /// <summary>Lo que no se vacía: la marca, y los avisos publicados, que no los escribe ningún visitante.</summary>
    private static readonly HashSet<Type> _seConservan = [typeof(MarcaDemo), typeof(AvisoPublicado)];

    /// <summary>Al arrancar, antes de atender a nadie: migra, marca la base si está vacía y la deja con los datos de ejemplo.</summary>
    public async Task PrepararAsync(CancellationToken ct)
    {
        await using (var ambito = ambitos.CreateAsyncScope())
        {
            var db = ambito.ServiceProvider.GetRequiredService<VitaeDbContext>();
            await ComprobarAntesDeMigrarAsync(db, ct);
            await db.Database.MigrateAsync(ct);
            if (!await db.MarcasDemo.AnyAsync(ct))
            {
                // Si la base ya tiene personas o empresas, PostgreSQL lo rechaza y la API no arranca.
                db.MarcasDemo.Add(new MarcaDemo { MarcadaEn = reloj.GetUtcNow() });
                await db.SaveChangesAsync(ct);
            }
        }

        await avisos.AsegurarAsync(ct);
        await ReiniciarAsync(ct);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var falta = estado.ReiniciaEn - reloj.GetUtcNow();
            if (falta > TimeSpan.Zero)
            {
                await Task.Delay(falta, reloj, stoppingToken);
            }

            try
            {
                await ReiniciarAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "La demo no se pudo reiniciar y sigue como estaba. Se vuelve a intentar en un minuto");
                estado.Aplazar(_otroIntento);
            }
        }
    }

    /// <summary>Vacía y vuelve a sembrar en una sola transacción: si algo falla, no cambia nada.</summary>
    public async Task ReiniciarAsync(CancellationToken ct)
    {
        using var cierre = await compuerta.CerrarAsync(_esperaMaxima, ct);
        await using var ambito = ambitos.CreateAsyncScope();
        var db = ambito.ServiceProvider.GetRequiredService<VitaeDbContext>();
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);

        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '10s'", ct);
        await ExigirBaseDeDemoAsync(db, ct);

        // TRUNCATE y no DELETE: los triggers del historial prohíben borrar filas, también aquí. Sin CASCADE: si una tabla nueva
        // depende de estas y no está en el modelo, falla en vez de vaciarla.
        var tablas = db.Model.GetEntityTypes()
            .Where(t => !_seConservan.Contains(t.ClrType) && t.GetTableName() is not null)
            .Select(t => $"\"{t.GetTableName()}\"")
            .Distinct();
        var vaciar = $"TRUNCATE {string.Join(", ", tablas)}; ALTER SEQUENCE {LimitesHistorial.SecuenciaNumeroOrden} RESTART;";
        await db.Database.ExecuteSqlRawAsync(vaciar, ct);

        var contrasena = EstadoDemo.NuevaContrasena();
        await DatosDeEjemplo.SembrarAsync(ambito.ServiceProvider, contrasena, contrasena);
        await AutorizarClientesAsync(ambito.ServiceProvider, db, ct);
        // Al microsegundo, como lo guarda PostgreSQL: la app compara esta hora para saber si hubo un reinicio.
        var ahora = reloj.GetUtcNow();
        ahora = ahora.AddTicks(-(ahora.Ticks % TimeSpan.TicksPerMicrosecond));
        await db.MarcasDemo.ExecuteUpdateAsync(s => s.SetProperty(m => m.ReiniciadaEn, ahora), ct);
        await transaccion.CommitAsync(ct);

        estado.Empezar(ahora, contrasena);
        log.LogInformation("Demo reiniciada con los datos de ejemplo. El próximo reinicio es a las {ReiniciaEn}", estado.ReiniciaEn);
    }

    /// <summary>Las personas de ejemplo ya leyeron el aviso: un visitante no tiene que autorizar nada en nombre de otro.</summary>
    private static async Task AutorizarClientesAsync(IServiceProvider servicios, VitaeDbContext db, CancellationToken ct)
    {
        var autorizaciones = servicios.GetRequiredService<ServicioAutorizaciones>();
        var version = (await autorizaciones.VigenteAsync(ct)).Version;
        foreach (var id in await db.Usuarios.Where(u => u.Rol == Rol.Cliente).Select(u => u.Id).ToListAsync(ct))
        {
            await autorizaciones.RegistrarAsync(id, version, MedioAutorizacion.AlEntrar, ct);
        }
    }

    /// <summary>
    /// Antes de tocar nada, tampoco el esquema: una base con personas y sin la marca no es la de la demo, se llame como se llame.
    /// </summary>
    internal static async Task ComprobarAntesDeMigrarAsync(VitaeDbContext db, CancellationToken ct)
    {
        await ExigirNombreAsync(db, ct);
        if (!await PreguntarAsync(db, "to_regclass('public.usuario') IS NOT NULL", ct) || !await PreguntarAsync(db, "EXISTS (SELECT FROM usuario)", ct))
        {
            return;
        }

        if (!await PreguntarAsync(db, "to_regclass('public.marca_demo') IS NOT NULL", ct) || !await PreguntarAsync(db, "EXISTS (SELECT FROM marca_demo)", ct))
        {
            throw new InvalidOperationException("La base de ConnectionStrings:Demo ya tiene datos y no está marcada como demo. No se tocó.");
        }
    }

    /// <summary>Dentro de la transacción que borra, y sobre la conexión que va a borrar.</summary>
    private static async Task ExigirBaseDeDemoAsync(VitaeDbContext db, CancellationToken ct)
    {
        await ExigirNombreAsync(db, ct);
        if (!await PreguntarAsync(db, "EXISTS (SELECT FROM marca_demo)", ct))
        {
            throw new InvalidOperationException("Esta base no está marcada como demo. No se tocó.");
        }
    }

    private static async Task ExigirNombreAsync(VitaeDbContext db, CancellationToken ct)
    {
        if (!await PreguntarAsync(db, $"right(current_database(), {ModoDemo.Sufijo.Length}) = '{ModoDemo.Sufijo}'", ct))
        {
            throw new InvalidOperationException($"El nombre de esta base no termina en \"{ModoDemo.Sufijo}\". No se tocó.");
        }
    }

    /// <param name="db">La base.</param>
    /// <param name="condicion">Escrita en este archivo, nunca con datos de afuera.</param>
    /// <param name="ct">Cancelación.</param>
    private static Task<bool> PreguntarAsync(VitaeDbContext db, string condicion, CancellationToken ct)
    {
        var consulta = $"SELECT {condicion} AS \"Value\"";
        return db.Database.SqlQueryRaw<bool>(consulta).SingleAsync(ct);
    }
}
