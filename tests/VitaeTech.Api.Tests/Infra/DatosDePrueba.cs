using Microsoft.AspNetCore.Identity;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>Crea datos ficticios directamente en la base (con alcance de sistema), con nombres únicos por prueba.</summary>
public sealed class DatosDePrueba(Func<VitaeDbContext> crearContexto)
{
    public const string Contrasena = "contrasena-de-prueba-larga";

    private static readonly PasswordHasher<Usuario> _hasher = new();

    // Un hash calculado una sola vez: PBKDF2 es lento a propósito y las pruebas crean muchos usuarios.
    private static readonly Lazy<string> _hashContrasena = new(() => _hasher.HashPassword(null!, Contrasena));

    /// <summary>Admin compartido por todas las pruebas.</summary>
    public Usuario Admin { get; private set; } = null!;

    public async Task InicializarAsync()
    {
        Admin = await CrearUsuarioAsync(Rol.Admin);
    }

    public async Task<Usuario> CrearUsuarioAsync(Rol rol = Rol.Cliente, bool activo = true, DateTimeOffset? datosBorradosEn = null)
    {
        var id = Guid.NewGuid().ToString("N")[..10];
        var usuario = new Usuario
        {
            Nombre = $"Usuario {id}",
            Correo = $"u-{id}@pruebas.test",
            Rol = rol,
            Activo = activo,
            DatosBorradosEn = datosBorradosEn,
            HashContrasena = _hashContrasena.Value,
        };
        await using var db = crearContexto();
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return usuario;
    }

    public async Task<Empresa> CrearEmpresaAsync(bool activa = true)
    {
        var empresa = new Empresa
        {
            Nombre = $"Empresa {Guid.NewGuid().ToString("N")[..8]}",
            Tipo = TipoEmpresa.Empresa,
            Contacto = "contacto@pruebas.test",
            Activa = activa,
        };
        await using var db = crearContexto();
        db.Empresas.Add(empresa);
        await db.SaveChangesAsync();
        return empresa;
    }

    public async Task AsignarAsync(Usuario cliente, params Empresa[] empresas)
    {
        await using var db = crearContexto();
        foreach (var empresa in empresas)
        {
            db.Membresias.Add(new Membresia { UsuarioId = cliente.Id, EmpresaId = empresa.Id });
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Un equipo con su evento de alta. Con <paramref name="conFicha"/> en false simula un equipo migrado de antes de
    /// la ficha técnica.
    /// </summary>
    public async Task<Equipo> CrearEquipoAsync(Empresa empresa, EstadoEquipo estado = EstadoEquipo.Activo, Usuario? registradoPor = null,
        bool conFicha = true)
    {
        var autor = registradoPor ?? Admin;
        var equipo = new Equipo
        {
            EmpresaId = empresa.Id,
            CodigoQr = $"QR-{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}",
            Tipo = TipoEquipo.Portatil,
            Marca = "Marca de prueba",
            Modelo = "Modelo de prueba",
            Serial = Guid.NewGuid().ToString("N")[..10],
            Estado = estado,
            RegistradoPor = autor.Id,
            RegistradoEn = DateTimeOffset.UtcNow.AddMinutes(-5),
            Ficha = !conFicha ? null : new FichaTecnica
            {
                Procesador = "Procesador de prueba",
                RamGb = 8,
                AlmacenamientoTipo = TipoAlmacenamiento.Ssd,
                AlmacenamientoGb = 256,
                SistemaOperativo = "Sistema de prueba",
                VersionSo = "1.0",
                UsoPrincipal = "Pruebas",
                AsignadoA = "Área de pruebas",
            },
        };
        equipo.Eventos.Add(new EventoAlta { Fecha = equipo.RegistradoEn, AutorId = autor.Id, RolAutor = autor.Rol });
        await using var db = crearContexto();
        db.Equipos.Add(equipo);
        await db.SaveChangesAsync();
        return equipo;
    }

    /// <summary>Una empresa con <paramref name="cantidad"/> equipos.</summary>
    public async Task<(Empresa Empresa, List<Equipo> Equipos)> CrearEmpresaConEquiposAsync(int cantidad = 2, bool activa = true)
    {
        var empresa = await CrearEmpresaAsync(activa);
        var equipos = new List<Equipo>();
        for (var i = 0; i < cantidad; i++)
        {
            equipos.Add(await CrearEquipoAsync(empresa));
        }

        return (empresa, equipos);
    }

    public VitaeDbContext NuevoContexto() => crearContexto();
}
