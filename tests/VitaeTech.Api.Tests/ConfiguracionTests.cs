using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// La API se niega a arrancar con una configuración que la dejaría rota. Estas pruebas no usan base de datos:
/// fuera de Development no se aplican migraciones al iniciar.
/// </summary>
public sealed class ConfiguracionTests
{
    [Theory]
    [InlineData(null, "Falta App:UrlFrontend")]
    [InlineData("", "Falta App:UrlFrontend")]
    [InlineData("http://localhost:5173", "apunta a localhost en Production")]
    [InlineData("https://LOCALHOST", "apunta a localhost en Production")]
    [InlineData("http://127.0.0.1:8080", "apunta a 127.0.0.1 en Production")]
    [InlineData("http://[::1]:5173", "en Production")]
    [InlineData("https://app.localhost", "apunta a app.localhost en Production")]
    [InlineData("app.vitae.test", "no es una dirección http o https válida")]
    [InlineData("ftp://app.vitae.test", "no es una dirección http o https válida")]
    public void En_production_no_arranca_sin_una_url_publica_del_frontend(string? urlApp, string mensaje)
    {
        using var fabrica = Fabrica("Production", urlApp);

        var error = Assert.ThrowsAny<Exception>(() => fabrica.Server);

        var validacion = Assert.Single(Cadena(error).OfType<OptionsValidationException>().Distinct());
        Assert.Contains(mensaje, validacion.Message, StringComparison.Ordinal);
        Assert.Contains("App__UrlFrontend", validacion.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void En_production_arranca_con_una_url_publica()
    {
        using var fabrica = Fabrica("Production", "https://app.vitae.test");

        Assert.NotNull(fabrica.Server);
    }

    [Theory]
    [InlineData("NombreComercial", "", "Falta App:Tecnico:NombreComercial")]
    [InlineData("Telefono", "", "Falta App:Tecnico:Telefono")]
    [InlineData("Correo", "", "Falta App:Tecnico:Correo")]
    [InlineData("NombreComercial", "X", "entre 2 y 100 caracteres")]
    [InlineData("Telefono", "llamar al 3000", "solo admite números")]
    [InlineData("Correo", "contacto-sin-arroba", "no es un correo válido")]
    [InlineData("Nit", "900 123 456", "App__Tecnico__Nit")]
    public void No_arranca_sin_los_datos_del_tecnico_que_van_en_la_orden_y_en_la_politica(string campo, string valor, string mensaje)
    {
        using var fabrica = Fabrica("Production", "https://app.vitae.test", (campo, valor));

        var error = Assert.ThrowsAny<Exception>(() => fabrica.Server);

        var validacion = Assert.Single(Cadena(error).OfType<OptionsValidationException>().Distinct());
        Assert.Contains(mensaje, validacion.Message, StringComparison.Ordinal);
        Assert.Contains($"App__Tecnico__{campo}", validacion.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Nit")]
    [InlineData("Domicilio")]
    [InlineData("Direccion")]
    public void Lo_que_la_politica_no_muestra_puede_faltar_y_activarlo_vacio_no_deja_arrancar(string campo)
    {
        using var sinEl = Fabrica("Production", "https://app.vitae.test", (campo, ""));
        Assert.NotNull(sinEl.Server);

        using var activado = Fabrica("Production", "https://app.vitae.test", (campo, ""), ($"Mostrar{campo}", "true"));
        var error = Assert.ThrowsAny<Exception>(() => activado.Server);
        var validacion = Assert.Single(Cadena(error).OfType<OptionsValidationException>().Distinct());
        Assert.Contains($"Falta App:Tecnico:{campo}", validacion.Message, StringComparison.Ordinal);
    }

    /// <summary>En Development, localhost es lo esperado: viene en appsettings.Development.json, con datos de técnico ficticios.</summary>
    [Fact]
    public void En_development_arranca_con_localhost_sin_configurar_nada()
    {
        using var fabrica = Fabrica("Development", urlApp: null);

        Assert.NotNull(fabrica.Server);
    }

    /// <summary>
    /// Una API en el entorno dado. Development trae sus propios datos de técnico, ficticios; los demás entornos llevan
    /// los de las pruebas, con <paramref name="cambios"/> aplicados.
    /// </summary>
    private static WebApplicationFactory<Program> Fabrica(string entorno, string? urlApp, params (string Campo, string Valor)[] cambios) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(web =>
        {
            if (entorno != "Development")
            {
                var datos = new Dictionary<string, string?>
                {
                    ["NombreComercial"] = ApiFixture.Tecnico.NombreComercial,
                    ["Telefono"] = ApiFixture.Tecnico.Telefono,
                    ["Correo"] = ApiFixture.Tecnico.Correo,
                    ["Nit"] = ApiFixture.Tecnico.Nit,
                    ["Domicilio"] = ApiFixture.Tecnico.Domicilio,
                    ["Direccion"] = ApiFixture.Tecnico.Direccion,
                };
                foreach (var (campo, valor) in cambios)
                {
                    datos[campo] = valor;
                }

                foreach (var (campo, valor) in datos)
                {
                    web.UseSetting($"App:Tecnico:{campo}", valor);
                }
            }

            web.UseEnvironment(entorno);
            web.UseSetting("Jwt:Clave", ApiFixture.ClaveJwtPruebas);
            web.UseSetting("ConnectionStrings:Postgres", "Host=no-se-usa;Database=no-se-usa");
            web.UseSetting("BaseDatos:AplicarMigraciones", "false");
            if (urlApp is not null)
            {
                web.UseSetting("App:UrlFrontend", urlApp);
            }
        });

    private static IEnumerable<Exception> Cadena(Exception error)
    {
        for (Exception? actual = error; actual is not null; actual = actual.InnerException)
        {
            yield return actual;
            if (actual is AggregateException agregada)
            {
                foreach (var interna in agregada.InnerExceptions.SelectMany(Cadena))
                {
                    yield return interna;
                }
            }
        }
    }
}
