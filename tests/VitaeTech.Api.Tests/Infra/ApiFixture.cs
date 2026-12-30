using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Privacidad;

namespace VitaeTech.Api.Tests.Infra;

/// <summary>
/// Un PostgreSQL real (Testcontainers) y la API completa en memoria (WebApplicationFactory),
/// compartidos por todas las pruebas de la colección. Cada prueba crea sus propios datos con ids únicos.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    /// <summary>Clave JWT solo para pruebas (no es un secreto: no firma nada fuera de este proceso).</summary>
    public const string ClaveJwtPruebas = "clave-de-pruebas-de-vitae-tech-con-mas-de-32-caracteres";

    /// <summary>Frontend ficticio de las invitaciones y del QR (se configura con "/" al final a propósito).</summary>
    public const string UrlFrontend = "https://app.vitae.test";

    /// <summary>Datos del técnico con los que arranca la API de pruebas (encabezan la orden de servicio).</summary>
    public static readonly OpcionesTecnico Tecnico = new()
    {
        NombreComercial = "Servicio Técnico de Pruebas",
        Telefono = "601 555 0100",
        Correo = "tecnico@pruebas.test",
        Nit = "900123456-7",
        Domicilio = "Ciudad de Pruebas",
        Direccion = "Calle 0 # 0-01",
    };

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("vitae_pruebas")
        // Como en docker-compose.yml: sin esto, un error escribe la fila completa en los registros.
        .WithCommand("-c", "log_error_verbosity=terse")
        .Build();

    public WebApplicationFactory<Program> Fabrica { get; private set; } = null!;
    public string CadenaConexion { get; private set; } = null!;
    public DatosDePrueba Datos { get; private set; } = null!;

    /// <summary>Retiene guardados concurrentes de un equipo (ver <see cref="BarreraDeGuardado"/>).</summary>
    public BarreraDeGuardado Barrera { get; } = new();

    /// <summary>Cuenta los comandos SQL de una petición, para probar que una lista no hace consultas por fila.</summary>
    public ContadorDeComandos Comandos { get; } = new();

    /// <summary>Lo que la API escribe en sus registros, para probar que ahí no quedan datos personales.</summary>
    public RegistrosDeLaApi Registros { get; } = new();

    /// <summary>Lo que PostgreSQL ha escrito en los suyos.</summary>
    public async Task<string> RegistrosDePostgresAsync()
    {
        var (salida, errores) = await _postgres.GetLogsAsync();
        return salida + errores;
    }

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        var cadena = CadenaConexion = _postgres.GetConnectionString();

        Fabrica = new WebApplicationFactory<Program>().WithWebHostBuilder(web =>
        {
            web.UseEnvironment("Testing");
            web.UseSetting("ConnectionStrings:Postgres", cadena);
            web.UseSetting("Jwt:Clave", ClaveJwtPruebas);
            web.UseSetting("BaseDatos:AplicarMigraciones", "true");
            web.UseSetting("Swagger:Habilitado", "true");
            web.UseSetting("App:UrlFrontend", UrlFrontend + "/");
            web.UseSetting("App:Tecnico:NombreComercial", Tecnico.NombreComercial);
            web.UseSetting("App:Tecnico:Telefono", Tecnico.Telefono);
            web.UseSetting("App:Tecnico:Correo", Tecnico.Correo);
            web.UseSetting("App:Tecnico:Nit", Tecnico.Nit);
            web.UseSetting("App:Tecnico:Domicilio", Tecnico.Domicilio);
            web.UseSetting("App:Tecnico:Direccion", Tecnico.Direccion);
            // Todas las pruebas comparten "IP" (TestServer no tiene); el límite real se prueba en LimiteIntentosTests.
            foreach (var cupo in new[] { "LoginPorCorreoEIp", "LoginPorIp", "RenovacionPorIp", "InvitacionPorIp", "AltasPorHora" })
            {
                web.UseSetting($"LimiteIntentos:{cupo}", "100000");
            }
            web.ConfigureLogging(l => l.AddProvider(Registros).AddFilter<RegistrosDeLaApi>(null, LogLevel.Trace));
            web.ConfigureTestServices(s => s.ConfigureDbContext<VitaeDbContext>(o => o.AddInterceptors(Barrera, Comandos)));
        });

        // Arranca la API (aplica las migraciones) antes de la primera prueba.
        _ = Fabrica.Server;
        // Y publica el aviso de privacidad: los clientes de prueba se crean ya autorizados.
        await Fabrica.Services.GetRequiredService<PublicadorAvisos>().AsegurarAsync(CancellationToken.None);

        var opciones = new DbContextOptionsBuilder<VitaeDbContext>()
            .UseNpgsql(cadena)
            .UseSnakeCaseNamingConvention()
            .Options;
        Datos = new DatosDePrueba(() => new VitaeDbContext(opciones, ContextoSistema.Instancia));
        await Datos.InicializarAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Fabrica.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public HttpClient ClienteAnonimo() => Fabrica.CreateClient();

    /// <summary>Un cliente que, como la app, envía la versión vigente de lo que edita (ver <see cref="VersionAlDia"/>).</summary>
    public HttpClient ClienteAlDia() => Fabrica.CreateDefaultClient(new VersionAlDia(CadenaConexion));

    /// <summary>Un contexto directo contra la base con el alcance indicado, para probar los filtros globales.</summary>
    public VitaeDbContext ContextoCon(AlcanceDatos alcance, Guid? usuarioId = null) =>
        new(new DbContextOptionsBuilder<VitaeDbContext>().UseNpgsql(CadenaConexion).UseSnakeCaseNamingConvention().Options,
            new ContextoFijo(alcance, usuarioId ?? Guid.NewGuid()));

    private sealed class ContextoFijo(AlcanceDatos alcance, Guid usuarioId) : IContextoUsuario
    {
        public Guid? UsuarioId => usuarioId;
        public AlcanceDatos Alcance => alcance;
    }
}

[CollectionDefinition(Nombre)]
public sealed class ColeccionApi : ICollectionFixture<ApiFixture>
{
    public const string Nombre = "API con PostgreSQL real";
}
