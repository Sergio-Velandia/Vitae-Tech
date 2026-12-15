using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Datos;

public class VitaeDbContext(DbContextOptions<VitaeDbContext> opciones) : DbContext(opciones)
{
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Membresia> Membresias => Set<Membresia>();
    public DbSet<Equipo> Equipos => Set<Equipo>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VitaeDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<TipoEmpresa>().HaveConversion<ConvertidorEnumSnakeCase<TipoEmpresa>>().HaveMaxLength(20);
        configurationBuilder.Properties<Rol>().HaveConversion<ConvertidorEnumSnakeCase<Rol>>().HaveMaxLength(20);
        configurationBuilder.Properties<EstadoEquipo>().HaveConversion<ConvertidorEnumSnakeCase<EstadoEquipo>>().HaveMaxLength(20);
    }
}
