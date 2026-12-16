using System.Net;
using System.Net.Http.Json;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>Un cliente es solo lectura: cualquier escritura o gestión responde 403.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class AutorizacionTests(ApiFixture api)
{
    [Fact]
    public async Task Cliente_no_puede_crear_editar_ni_borrar_equipos_ni_siquiera_de_su_empresa()
    {
        var (a, equipos) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, a);
        var http = await api.ClienteComoAsync(cliente);
        var id = equipos[0].Id;

        var crear = await http.PostAsJsonAsync("/api/equipos",
            new { empresaId = a.Id, tipo = "portátil", marca = "X", modelo = "Y", serial = "Z" }, Http.Json);
        var editar = await http.PutAsJsonAsync($"/api/equipos/{id}",
            new { tipo = "portátil", marca = "X", modelo = "Y", serial = "Z", estado = "activo" }, Http.Json);
        var borrar = await http.DeleteAsync($"/api/equipos/{id}");

        Assert.Equal(HttpStatusCode.Forbidden, crear.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, editar.StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, borrar.StatusCode);

        // Y el equipo sigue intacto.
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/equipos/{id}")).StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/empresas")]
    [InlineData("POST", "/api/empresas")]
    [InlineData("GET", "/api/usuarios")]
    [InlineData("POST", "/api/usuarios")]
    public async Task Cliente_no_accede_a_la_gestion_de_empresas_ni_usuarios(string metodo, string ruta)
    {
        var cliente = await api.Datos.CrearUsuarioAsync();
        var http = await api.ClienteComoAsync(cliente);

        var peticion = new HttpRequestMessage(new HttpMethod(metodo), ruta);
        if (metodo == "POST")
        {
            peticion.Content = JsonContent.Create(new { }, options: Http.Json);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(peticion)).StatusCode);
    }

    [Fact]
    public async Task Cliente_no_puede_asignarse_ni_quitarse_membresias()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        var http = await api.ClienteComoAsync(cliente);

        Assert.Equal(HttpStatusCode.Forbidden, (await http.PutAsync($"/api/usuarios/{cliente.Id}/membresias/{empresa.Id}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.DeleteAsync($"/api/usuarios/{cliente.Id}/membresias/{empresa.Id}")).StatusCode);
    }
}
