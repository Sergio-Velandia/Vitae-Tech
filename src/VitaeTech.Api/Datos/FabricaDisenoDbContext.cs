using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using VitaeTech.Api.Acceso;

namespace VitaeTech.Api.Datos;

/// <summary>Solo para `dotnet ef migrations`: crea el contexto sin arrancar la API ni conectarse.</summary>
internal sealed class FabricaDisenoDbContext : IDesignTimeDbContextFactory<VitaeDbContext>
{
    public VitaeDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<VitaeDbContext>()
            .UseNpgsql("Host=localhost;Database=vitae_diseno")
            .UseSnakeCaseNamingConvention()
            .Options,
            ContextoSistema.Instancia);
}
