using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>Los errores de validación salen en español, también los de atributos sin mensaje propio.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class MensajesDeValidacionTests(ApiFixture api)
{
    [Fact]
    public async Task El_alta_con_datos_vacios_responde_en_espanol_por_campo()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsJsonAsync("/api/equipos", new
        {
            empresaId = empresa.Id,
            marca = "",
            modelo = "Modelo",
            serial = "SN-1",
            ficha = new { procesador = "", ramGb = 0, almacenamientoGb = 0, sistemaOperativo = "S", versionSo = "1", usoPrincipal = "Uso", asignadoA = "Área" },
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Los datos no son válidos.", cuerpo.GetProperty("title").GetString());
        var errores = cuerpo.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(m => m.GetString()!).ToList());

        Assert.Contains("Este dato es obligatorio.", errores["Tipo"]);
        Assert.Contains("Este dato es obligatorio.", errores["Marca"]);
        Assert.Contains("Debe estar entre 1 y 4096.", errores["Ficha.RamGb"]);
        Assert.Contains("Debe tener entre 2 y 200 caracteres.", errores["Ficha.SistemaOperativo"]);
        Assert.Contains("Este dato es obligatorio.", errores["Ficha.AlmacenamientoTipo"]);
        Assert.All(errores.Values.SelectMany(m => m), m => Assert.DoesNotContain("field", m, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Los_mensajes_propios_se_conservan()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var equipo = await api.Datos.CrearEquipoAsync(empresa);

        var respuesta = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/baja", new { motivo = "x" });

        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("El motivo debe tener entre 5 y 500 caracteres.",
            cuerpo.GetProperty("errors").GetProperty("Motivo")[0].GetString());
    }

    [Fact]
    public async Task Un_correo_mal_escrito_en_el_login_responde_en_espanol()
    {
        var respuesta = await api.ClienteAnonimo().PostAsJsonAsync("/api/auth/login", new { correo = "sin-arroba", contrasena = "algo" });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Escribe un correo completo, como nombre@empresa.com.",
            cuerpo.GetProperty("errors").GetProperty("Correo")[0].GetString());
    }
}
