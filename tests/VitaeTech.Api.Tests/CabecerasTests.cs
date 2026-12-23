using System.Net;
using System.Net.Http.Json;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>nosniff en toda respuesta y no-store en todo lo de /api, también cuando responde un error.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class CabecerasTests(ApiFixture api)
{
    [Fact]
    public async Task Toda_respuesta_lleva_nosniff_y_las_de_la_api_no_se_guardan()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var admin = await api.ClienteComoAsync(await api.Datos.CrearUsuarioAsync(Rol.Admin));
        var anonimo = api.Fabrica.CreateClient();

        foreach (var (respuesta, estado) in new[]
        {
            (await admin.GetAsync("/api/equipos"), HttpStatusCode.OK),
            (await admin.GetAsync($"/api/equipos/{equipo.Id}/etiqueta"), HttpStatusCode.OK),
            (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial.pdf"), HttpStatusCode.OK),
            (await admin.GetAsync("/api/equipos/codigo/VT-NOEXISTE"), HttpStatusCode.NotFound),
            (await admin.PostAsJsonAsync("/api/equipos", new { }, Http.Json), HttpStatusCode.BadRequest),
            (await admin.GetAsync("/api/ruta-que-no-existe"), HttpStatusCode.NotFound),
            (await anonimo.GetAsync("/api/auth/me"), HttpStatusCode.Unauthorized),
        })
        {
            Assert.Equal(estado, respuesta.StatusCode);
            Assert.Equal(["nosniff"], respuesta.Headers.GetValues("X-Content-Type-Options"));
            Assert.True(respuesta.Headers.CacheControl?.NoStore, respuesta.RequestMessage!.RequestUri!.ToString());
        }

        var swagger = await anonimo.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(["nosniff"], swagger.Headers.GetValues("X-Content-Type-Options"));
    }
}
