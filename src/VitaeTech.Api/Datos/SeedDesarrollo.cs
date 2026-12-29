using Microsoft.EntityFrameworkCore;

namespace VitaeTech.Api.Datos;

/// <summary>
/// Datos de ejemplo SOLO para desarrollo local. Todos son ficticios.
/// Las credenciales de prueba viven únicamente aquí (nunca en el README).
/// Solo se ejecuta con ASPNETCORE_ENVIRONMENT=Development y BaseDatos:SembrarDatosDesarrollo=true,
/// y solo si la base está vacía.
/// </summary>
public static class SeedDesarrollo
{
    // Credenciales de prueba (ficticias, solo desarrollo).
    public const string CorreoAdmin = "admin@vitaetech.test";
    public const string ContrasenaAdmin = "Admin-Desarrollo-2026";
    public const string CorreoClienteDosEmpresas = "laura.gomez@vitaetech.test";
    public const string CorreoClienteUnaEmpresa = "andres.rojas@vitaetech.test";
    public const string ContrasenaClientes = "Cliente-Desarrollo-2026";

    public static async Task EjecutarAsync(IServiceProvider servicios)
    {
        var db = servicios.GetRequiredService<VitaeDbContext>();
        var log = servicios.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SeedDesarrollo));

        if (await db.Usuarios.IgnoreQueryFilters().AnyAsync())
        {
            log.LogInformation("Seed de desarrollo omitido: la base ya tiene usuarios");
            return;
        }

        await DatosDeEjemplo.SembrarAsync(servicios, ContrasenaAdmin, ContrasenaClientes);
        log.LogInformation("Seed de desarrollo aplicado: 1 admin, 3 empresas, 2 clientes y 7 equipos con sus eventos (todo ficticio)");
    }
}
