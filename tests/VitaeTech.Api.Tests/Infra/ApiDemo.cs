using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>Una API en modo demo con una base propia, recién creada en el PostgreSQL de las pruebas.</summary>
public sealed class ApiDemo(string cadena, WebApplicationFactory<Program> fabrica) : IAsyncDisposable
{
    public string Cadena => cadena;
    public WebApplicationFactory<Program> Fabrica => fabrica;
    public ReinicioDemo Reinicio => fabrica.Services.GetRequiredService<ReinicioDemo>();
    public EstadoDemo Estado => fabrica.Services.GetRequiredService<EstadoDemo>();

    private static string? _plantilla;

    /// <summary>
    /// Crea una base y devuelve su cadena de conexión: vacía del todo, o ya migrada y sin datos. Las migradas se copian de una plantilla,
    /// porque aplicar todas las migraciones en cada prueba tarda varios segundos.
    /// </summary>
    public static async Task<string> NuevaBaseAsync(ApiFixture api, string sufijo = ModoDemo.Sufijo, bool migrada = true)
    {
        var plantilla = "template1";
        if (migrada)
        {
            // Las pruebas de la colección van una por una: no hay dos creando la plantilla a la vez.
            if (_plantilla is null)
            {
                var deOrigen = await NuevaBaseAsync(api, "_plantilla", migrada: false);
                await using var db = Contexto(deOrigen);
                await db.Database.MigrateAsync();
                _plantilla = new NpgsqlConnectionStringBuilder(deOrigen).Database;
            }

            plantilla = _plantilla!;
        }

        var nombre = $"b{Guid.NewGuid().ToString("N")[..12]}{sufijo}";
        await EjecutarAsync(api.CadenaConexion, $"CREATE DATABASE {nombre} TEMPLATE {plantilla}");
        // Sin pool: cada base se usa una vez y no debe dejar conexiones abiertas en el contenedor.
        return new NpgsqlConnectionStringBuilder(api.CadenaConexion) { Database = nombre, Pooling = false }.ConnectionString;
    }

    /// <summary>La API en modo demo sobre esa base. Arranca al pedir <c>Fabrica.Server</c>.</summary>
    public static WebApplicationFactory<Program> CrearFabrica(string cadena, params (string Clave, string Valor)[] ajustes) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(web =>
        {
            web.UseEnvironment("Demo");
            web.UseSetting("Demo:Habilitada", "true");
            web.UseSetting("ConnectionStrings:Demo", cadena);
            web.UseSetting("Jwt:Clave", ApiFixture.ClaveJwtPruebas);
            web.UseSetting("App:UrlFrontend", ApiFixture.UrlFrontend);
            foreach (var (clave, valor) in ajustes)
            {
                web.UseSetting(clave, valor);
            }
        });

    public static async Task<ApiDemo> IniciarAsync(ApiFixture api, params (string Clave, string Valor)[] ajustes)
    {
        var cadena = await NuevaBaseAsync(api);
        var fabrica = CrearFabrica(cadena, ajustes);
        _ = fabrica.Server;
        return new ApiDemo(cadena, fabrica);
    }

    public static VitaeDbContext Contexto(string cadena) =>
        new(new DbContextOptionsBuilder<VitaeDbContext>().UseNpgsql(cadena).UseSnakeCaseNamingConvention().Options, ContextoSistema.Instancia);

    public static async Task EjecutarAsync(string cadena, string sql)
    {
        await using var conexion = new NpgsqlConnection(cadena);
        await conexion.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexion);
        await comando.ExecuteNonQueryAsync();
    }

    public static async Task<T> LeerAsync<T>(string cadena, string sql)
    {
        await using var conexion = new NpgsqlConnection(cadena);
        await conexion.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexion);
        return (T)(await comando.ExecuteScalarAsync())!;
    }

    public ValueTask DisposeAsync() => fabrica.DisposeAsync();
}
