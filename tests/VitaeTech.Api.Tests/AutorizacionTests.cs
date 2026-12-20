using System.Net;
using System.Net.Http.Json;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Un cliente solo registra equipos (quedan pendientes) y da de baja los suyos. Revisar equipos y gestionar empresas
/// o usuarios responde 403.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public sealed class AutorizacionTests(ApiFixture api)
{
    [Fact]
    public async Task Cliente_no_puede_editar_borrar_confirmar_ni_rechazar_equipos_ni_siquiera_los_suyos()
    {
        var a = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, a);
        var equipo = await api.Datos.CrearEquipoAsync(a, EstadoEquipo.Pendiente, registradoPor: cliente);
        var http = await api.ClienteComoAsync(cliente);
        var id = equipo.Id;

        var editar = await http.PutAsJsonAsync($"/api/equipos/{id}",
            new { tipo = "portatil", marca = "X", modelo = "Y", serial = "Z", estado = "activo" }, Http.Json);
        var borrar = await http.DeleteAsync($"/api/equipos/{id}");
        var confirmar = await http.PostAsJsonAsync($"/api/equipos/{id}/confirmacion", Cuerpos.Confirmacion(), Http.Json);
        var rechazar = await http.PostAsJsonAsync($"/api/equipos/{id}/rechazo", new { motivo = "Lo rechazo yo mismo" }, Http.Json);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, editar.StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, borrar.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, confirmar.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, rechazar.StatusCode);

        // Y el equipo sigue intacto, pendiente de revisión.
        var visto = await (await http.GetAsync($"/api/equipos/{id}")).LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.Pendiente, visto.Estado);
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
