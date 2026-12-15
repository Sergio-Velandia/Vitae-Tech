using Microsoft.EntityFrameworkCore;

namespace VitaeTech.Api.Datos;

public static class ConfiguracionDatos
{
    /// <summary>Registra el DbContext. La cadena llega por variable de entorno (ConnectionStrings__Postgres) o user-secrets.</summary>
    public static IServiceCollection AddDatosVitae(this IServiceCollection services)
    {
        // La cadena se lee al crear el contexto (no al registrar) para respetar la configuración final.
        services.AddDbContext<VitaeDbContext>((sp, o) => o
            .UseNpgsql(CadenaConexion(sp.GetRequiredService<IConfiguration>()))
            .UseSnakeCaseNamingConvention());
        return services;
    }

    public static string CadenaConexion(IConfiguration config) =>
        config.GetConnectionString("Postgres")
        ?? throw new InvalidOperationException(
            "Falta la cadena de conexión ConnectionStrings:Postgres. Defínela con la variable ConnectionStrings__Postgres o con user-secrets.");

    /// <summary>Aplica las migraciones pendientes y, solo en Development, siembra datos ficticios.</summary>
    public static async Task PrepararBaseDatosAsync(this WebApplication app)
    {
        var config = app.Configuration;
        if (!config.GetValue("BaseDatos:AplicarMigraciones", false))
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VitaeDbContext>();
        await db.Database.MigrateAsync();

        if (app.Environment.IsDevelopment() && config.GetValue("BaseDatos:SembrarDatosDesarrollo", false))
        {
            await SeedDesarrollo.EjecutarAsync(scope.ServiceProvider);
        }
    }
}
