using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Usuarios;

namespace VitaeTech.Api.Datos;

/// <summary>
/// Contexto de EF Core. Aquí vive el aislamiento entre empresas (filtros globales): ningún controlador
/// filtra por empresa a mano. El alcance sale de <see cref="IContextoUsuario"/>.
/// </summary>
public class VitaeDbContext(DbContextOptions<VitaeDbContext> opciones, IContextoUsuario contextoUsuario) : DbContext(opciones)
{
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Membresia> Membresias => Set<Membresia>();
    public DbSet<Equipo> Equipos => Set<Equipo>();
    public DbSet<FichaTecnica> Fichas => Set<FichaTecnica>();
    public DbSet<Evento> Eventos => Set<Evento>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Invitacion> Invitaciones => Set<Invitacion>();

    // EF evalúa estas propiedades en cada consulta (son miembros del contexto), no al construir el modelo.
    private AlcanceDatos Alcance => contextoUsuario.Alcance;
    private Guid UsuarioActualId => contextoUsuario.UsuarioId ?? Guid.Empty;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Equipo -> Empresa es obligatoria y ambas tienen filtro. Es coherente: si un equipo es visible,
        // su empresa también lo es (mismo criterio de membresía y empresa activa).
        optionsBuilder.ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VitaeDbContext).Assembly);

        // Admin (alcance Total): todo, de forma explícita.
        // Cliente (alcance Empresas): solo empresas activas donde tiene membresía, consultada en cada petición:
        // quitar una membresía corta el acceso de inmediato.
        // Cualquier otro caso (Ninguno): nada.
        modelBuilder.Entity<Empresa>().HasQueryFilter(empresa =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == empresa.Id)));

        modelBuilder.Entity<Equipo>().HasQueryFilter(equipo =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == equipo.EmpresaId)));

        // La ficha sigue exactamente el criterio de su equipo.
        modelBuilder.Entity<FichaTecnica>().HasQueryFilter(ficha =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && ficha.Equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == ficha.Equipo.EmpresaId)));

        // Los eventos también siguen el criterio de su equipo.
        modelBuilder.Entity<Evento>().HasQueryFilter(evento =>
            Alcance == AlcanceDatos.Total
            || (Alcance == AlcanceDatos.Empresas
                && evento.Equipo.Empresa.Activa
                && Membresias.Any(m => m.UsuarioId == UsuarioActualId && m.EmpresaId == evento.Equipo.EmpresaId)));
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<TipoEmpresa>().HaveConversion<ConvertidorEnumSnakeCase<TipoEmpresa>>().HaveMaxLength(20);
        configurationBuilder.Properties<Rol>().HaveConversion<ConvertidorEnumSnakeCase<Rol>>().HaveMaxLength(20);
        configurationBuilder.Properties<EstadoEquipo>().HaveConversion<ConvertidorEnumSnakeCase<EstadoEquipo>>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoEquipo>().HaveConversion<ConvertidorEnumSnakeCase<TipoEquipo>>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoAlmacenamiento>().HaveConversion<ConvertidorEnumSnakeCase<TipoAlmacenamiento>>().HaveMaxLength(20);
        configurationBuilder.Properties<EstadoFisico>().HaveConversion<ConvertidorEnumSnakeCase<EstadoFisico>>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoEvento>().HaveConversion<ConvertidorEnumSnakeCase<TipoEvento>>().HaveMaxLength(20);
    }
}
