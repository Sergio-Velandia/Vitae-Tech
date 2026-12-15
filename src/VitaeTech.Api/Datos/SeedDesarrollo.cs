using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Dominio;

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
        var hasher = servicios.GetRequiredService<IPasswordHasher<Usuario>>();
        var log = servicios.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SeedDesarrollo));

        if (await db.Usuarios.IgnoreQueryFilters().AnyAsync())
        {
            log.LogInformation("Seed de desarrollo omitido: la base ya tiene usuarios");
            return;
        }

        var admin = Usuario(hasher, "Técnico Vitae (admin de prueba)", CorreoAdmin, ContrasenaAdmin, Rol.Admin);
        var laura = Usuario(hasher, "Laura Gómez (ficticia)", CorreoClienteDosEmpresas, ContrasenaClientes, Rol.Cliente);
        var andres = Usuario(hasher, "Andrés Rojas (ficticio)", CorreoClienteUnaEmpresa, ContrasenaClientes, Rol.Cliente);

        var trebol = new Empresa { Nombre = "Papelería El Trébol (ficticia)", Tipo = TipoEmpresa.Empresa, Contacto = "contacto@trebol.test" };
        var patitas = new Empresa { Nombre = "Veterinaria Patitas (ficticia)", Tipo = TipoEmpresa.Empresa, Contacto = "+57 300 000 0000" };
        var rojas = new Empresa { Nombre = "Andrés Rojas, persona natural (ficticia)", Tipo = TipoEmpresa.PersonaNatural, Contacto = "andres.rojas@vitaetech.test" };

        db.Usuarios.AddRange(admin, laura, andres);
        db.Empresas.AddRange(trebol, patitas, rojas);
        db.Membresias.AddRange(
            new Membresia { Usuario = laura, Empresa = trebol },
            new Membresia { Usuario = laura, Empresa = patitas },
            new Membresia { Usuario = andres, Empresa = rojas });

        var ahora = DateTimeOffset.UtcNow;
        db.Equipos.AddRange(
            Equipo(trebol, admin, ahora, "VT-TREB0001", "portátil", "Lenovo", "ThinkPad T14", "SN-TREB-0001", EstadoEquipo.Activo),
            Equipo(trebol, admin, ahora, "VT-TREB0002", "escritorio", "HP", "ProDesk 400", "SN-TREB-0002", EstadoEquipo.Activo),
            Equipo(trebol, admin, ahora, "VT-TREB0003", "impresora", "Epson", "EcoTank L3250", "SN-TREB-0003", EstadoEquipo.Pendiente),
            Equipo(patitas, admin, ahora, "VT-PATI0001", "portátil", "Dell", "Latitude 3440", "SN-PATI-0001", EstadoEquipo.Activo),
            Equipo(patitas, admin, ahora, "VT-PATI0002", "escritorio", "Lenovo", "ThinkCentre M70", "SN-PATI-0002", EstadoEquipo.DeBaja),
            Equipo(rojas, admin, ahora, "VT-ROJA0001", "portátil", "Asus", "Vivobook 15", "SN-ROJA-0001", EstadoEquipo.Activo));

        await db.SaveChangesAsync();
        log.LogInformation("Seed de desarrollo aplicado: 1 admin, 3 empresas, 2 clientes y 6 equipos (todo ficticio)");
    }

    private static Usuario Usuario(IPasswordHasher<Usuario> hasher, string nombre, string correo, string contrasena, Rol rol)
    {
        var usuario = new Usuario { Nombre = nombre, Correo = correo, Rol = rol };
        usuario.HashContrasena = hasher.HashPassword(usuario, contrasena);
        return usuario;
    }

    private static Equipo Equipo(Empresa empresa, Usuario admin, DateTimeOffset ahora, string qr, string tipo, string marca,
        string modelo, string serial, EstadoEquipo estado) =>
        new()
        {
            Empresa = empresa,
            CodigoQr = qr,
            Tipo = tipo,
            Marca = marca,
            Modelo = modelo,
            Serial = serial,
            Estado = estado,
            RegistradoPor = admin.Id,
            RegistradoEn = ahora,
        };
}
