using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// El reinicio de la demo borra una base completa. Cada prueba comprueba una de las barreras que le impiden borrar la que no es (RF-22).
/// Las bases son del contenedor de las pruebas y se crean para cada una.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public sealed class BarrerasDemoTests(ApiFixture api)
{
    private const string BaseDemo = "Host=no-se-usa;Database=vitae_demo";
    private const string BaseReal = "Host=no-se-usa;Database=vitae";

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    [InlineData("Testing")]
    public async Task Viene_apagada_y_en_modo_normal_sus_rutas_no_existen(string entorno)
    {
        await using var fabrica = Fabrica(entorno, ("ConnectionStrings:Postgres", BaseReal), ("BaseDatos:AplicarMigraciones", "false"));
        var http = fabrica.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync("/api/demo/entrada/tecnico", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync("/api/demo/entrada/cliente", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/api/demo")).StatusCode);
        // Ni están registradas, ni existe nada que pueda reiniciar.
        Assert.DoesNotContain(fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>(),
            e => e.RoutePattern.RawText!.Contains("demo", StringComparison.OrdinalIgnoreCase));
        Assert.Null(fabrica.Services.GetService<ReinicioDemo>());
        Assert.Null(fabrica.Services.GetService<EstadoDemo>());
    }

    [Fact]
    public async Task Una_ruta_que_no_existe_responde_404_con_sesion_o_sin_ella()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await api.ClienteAnonimo().GetAsync("/api/no-existe")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await (await api.ClienteComoAsync(api.Datos.Admin)).GetAsync("/api/no-existe")).StatusCode);
        // Y una que sí existe sigue pidiendo sesión.
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClienteAnonimo().GetAsync("/api/equipos")).StatusCode);
    }

    public static TheoryData<string, string, string[]> Dudas() => new()
    {
        { "Demo", "Solo admite true o false", ["Demo:Habilitada=si", $"ConnectionStrings:Demo={BaseDemo}"] },
        { "Demo", "Solo admite true o false", ["Demo:Habilitada=", $"ConnectionStrings:Demo={BaseDemo}"] },
        { "Demo", "Solo admite true o false", ["Demo:Habilitada=1", $"ConnectionStrings:Demo={BaseDemo}"] },
        // Las dos bases a la vez.
        { "Demo", "la base real", ["Demo:Habilitada=true", $"ConnectionStrings:Demo={BaseDemo}", $"ConnectionStrings:Postgres={BaseReal}"] },
        { "Demo", "Falta ConnectionStrings:Demo", ["Demo:Habilitada=true"] },
        { "Demo", "termine en \"_demo\"", ["Demo:Habilitada=true", $"ConnectionStrings:Demo={BaseReal}"] },
        { "Demo", "termine en \"_demo\"", ["Demo:Habilitada=true", "ConnectionStrings:Demo=Host=no-se-usa"] },
        { "Development", "entorno Development", ["Demo:Habilitada=true", $"ConnectionStrings:Demo={BaseDemo}"] },
        { "Demo", "SembrarDatosDesarrollo", ["Demo:Habilitada=true", $"ConnectionStrings:Demo={BaseDemo}", "BaseDatos:SembrarDatosDesarrollo=true"] },
        // Apagada, pero con algo de la demo puesto: no se adivina qué quería.
        { "Production", "no es true", [$"ConnectionStrings:Demo={BaseDemo}", $"ConnectionStrings:Postgres={BaseReal}"] },
        { "Production", "no es true", ["Demo:Habilitada=false", $"ConnectionStrings:Demo={BaseDemo}"] },
        { "Production", "no es true", ["Demo:MinutosEntreReinicios=5", $"ConnectionStrings:Postgres={BaseReal}"] },
        { "Demo", "no es true", [$"ConnectionStrings:Postgres={BaseReal}"] },
    };

    [Theory]
    [MemberData(nameof(Dudas))]
    public void Con_una_configuracion_ambigua_la_API_no_arranca(string entorno, string mensaje, string[] ajustes)
    {
        using var fabrica = Fabrica(entorno, [.. ajustes.Select(a => (a.Split('=', 2)[0], a.Split('=', 2)[1]))]);

        var error = Assert.Throws<InvalidOperationException>(() => fabrica.Server);

        Assert.Contains("la API no arranca", error.Message, StringComparison.Ordinal);
        Assert.Contains(mensaje, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_base_con_datos_y_sin_marca_no_se_toca_aunque_se_llame_demo()
    {
        // Como una base real restaurada con el nombre equivocado, y todavía sin la migración de la demo.
        var cadena = await ApiDemo.NuevaBaseAsync(api, migrada: false);
        await using (var db = ApiDemo.Contexto(cadena))
        {
            await AccessorExtensions.GetService<IMigrator>(db).MigrateAsync("MedioDeLaSolicitud");
            db.Usuarios.Add(Persona());
            await db.SaveChangesAsync();
        }

        var antes = await ApiDemo.LeerAsync<long>(cadena, "SELECT count(*) FROM \"__EFMigrationsHistory\"");
        await using var fabrica = ApiDemo.CrearFabrica(cadena);

        var error = Assert.ThrowsAny<Exception>(() => fabrica.Server);

        Assert.Contains("no está marcada como demo. No se tocó", error.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, await ApiDemo.LeerAsync<long>(cadena, "SELECT count(*) FROM usuario"));
        // Ni siquiera le aplicó las migraciones.
        Assert.Equal(antes, await ApiDemo.LeerAsync<long>(cadena, "SELECT count(*) FROM \"__EFMigrationsHistory\""));
    }

    [Fact]
    public async Task PostgreSQL_rechaza_la_marca_si_la_base_no_se_llama_demo()
    {
        var cadena = await ApiDemo.NuevaBaseAsync(api, "_real");

        var error = await Assert.ThrowsAsync<PostgresException>(() => ApiDemo.EjecutarAsync(cadena, "INSERT INTO marca_demo VALUES (1, now(), NULL)"));

        Assert.Contains("su nombre no termina en", error.MessageText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PostgreSQL_rechaza_la_marca_si_la_base_ya_tiene_personas_o_empresas(bool persona)
    {
        var cadena = await ApiDemo.NuevaBaseAsync(api);
        await using var db = ApiDemo.Contexto(cadena);
        if (persona)
        {
            db.Usuarios.Add(Persona());
        }
        else
        {
            db.Empresas.Add(new Empresa { Nombre = "Empresa real", Tipo = TipoEmpresa.Empresa, Contacto = "contacto@pruebas.test" });
        }

        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => ApiDemo.EjecutarAsync(cadena, "INSERT INTO marca_demo VALUES (1, now(), NULL)"));

        Assert.Contains("ya tiene datos", error.MessageText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PostgreSQL_rechaza_vaciar_cualquier_tabla_de_una_base_sin_marca()
    {
        await using var db = ApiDemo.Contexto(api.CadenaConexion);
        var tablas = db.Model.GetEntityTypes().Select(t => t.GetTableName()).OfType<string>().Distinct().Where(t => t != "marca_demo").ToList();
        Assert.True(tablas.Count >= 22);

        foreach (var tabla in tablas)
        {
            // Una tabla nueva sin su trigger falla aquí. Dentro de una transacción que se deshace: no arriesga los datos de las demás pruebas.
            await using var transaccion = await db.Database.BeginTransactionAsync();
            var vaciar = $"TRUNCATE \"{tabla}\" CASCADE";
            var error = await Record.ExceptionAsync(() => db.Database.ExecuteSqlRawAsync(vaciar));
            Assert.True(error is PostgresException { MessageText: var texto } && texto.Contains("no es la de la demo", StringComparison.Ordinal),
                $"PostgreSQL deja vaciar {tabla}: {error?.Message}");
        }
    }

    [Fact]
    public async Task Sin_la_marca_ni_la_API_ni_PostgreSQL_dejan_vaciar_la_base()
    {
        await using var demo = await ApiDemo.IniciarAsync(api);
        await ApiDemo.EjecutarAsync(demo.Cadena, "DELETE FROM marca_demo");

        var deLaApi = await Assert.ThrowsAsync<InvalidOperationException>(() => demo.Reinicio.ReiniciarAsync(CancellationToken.None));
        var deLaBase = await Assert.ThrowsAsync<PostgresException>(() => ApiDemo.EjecutarAsync(demo.Cadena, "TRUNCATE usuario CASCADE"));

        Assert.Contains("no está marcada como demo", deLaApi.Message, StringComparison.Ordinal);
        Assert.Contains("no es la de la demo", deLaBase.MessageText, StringComparison.Ordinal);
        Assert.Equal(3, await ApiDemo.LeerAsync<long>(demo.Cadena, "SELECT count(*) FROM usuario"));
    }

    [Fact]
    public async Task Con_la_marca_puesta_y_otro_nombre_tampoco_se_vacia()
    {
        // La demo renombrada, como si alguien la hubiera convertido en la real.
        string cadena;
        await using (var demo = await ApiDemo.IniciarAsync(api))
        {
            cadena = demo.Cadena;
        }

        var nombre = new NpgsqlConnectionStringBuilder(cadena).Database!;
        var otro = nombre.Replace("_demo", "_real", StringComparison.Ordinal);
        await ApiDemo.EjecutarAsync(api.CadenaConexion, $"ALTER DATABASE {nombre} RENAME TO {otro}");
        var renombrada = new NpgsqlConnectionStringBuilder(cadena) { Database = otro }.ConnectionString;

        await using var db = ApiDemo.Contexto(renombrada);
        var deLaApi = await Assert.ThrowsAsync<InvalidOperationException>(() => ReinicioDemo.ComprobarAntesDeMigrarAsync(db, CancellationToken.None));
        var deLaBase = await Assert.ThrowsAsync<PostgresException>(() => ApiDemo.EjecutarAsync(renombrada, "TRUNCATE usuario CASCADE"));

        Assert.Contains("no termina en \"_demo\"", deLaApi.Message, StringComparison.Ordinal);
        Assert.Contains("no es la de la demo", deLaBase.MessageText, StringComparison.Ordinal);
    }

    private static Usuario Persona() => new()
    {
        Nombre = "Persona de una base real",
        Correo = "persona@pruebas.test",
        Rol = Rol.Admin,
        HashContrasena = "no-se-usa",
    };

    private static WebApplicationFactory<Program> Fabrica(string entorno, params (string Clave, string Valor)[] ajustes) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(web =>
        {
            web.UseEnvironment(entorno);
            web.UseSetting("Jwt:Clave", ApiFixture.ClaveJwtPruebas);
            web.UseSetting("App:UrlFrontend", ApiFixture.UrlFrontend);
            web.UseSetting("App:Tecnico:NombreComercial", ApiFixture.Tecnico.NombreComercial);
            web.UseSetting("App:Tecnico:Telefono", ApiFixture.Tecnico.Telefono);
            web.UseSetting("App:Tecnico:Correo", ApiFixture.Tecnico.Correo);
            foreach (var (clave, valor) in ajustes)
            {
                web.UseSetting(clave, valor);
            }
        });
}
