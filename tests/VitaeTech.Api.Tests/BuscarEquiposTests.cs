using System.Net;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary><c>GET /api/equipos?buscar=</c>: parte del código VT, sin distinguir mayúsculas y sin ampliar lo visible.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class BuscarEquiposTests(ApiFixture api)
{
    [Fact]
    public async Task Encuentra_por_una_parte_del_codigo_sin_distinguir_mayusculas()
    {
        var (_, equipos) = await api.Datos.CrearEmpresaConEquiposAsync(3);
        var buscado = equipos[1];
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var fragmento = buscado.CodigoQr[3..11].ToLowerInvariant();
        var pagina = await (await admin.GetAsync($"/api/equipos?buscar=%20{fragmento}%20")).LeerAsync<ListaPaginada<EquipoDto>>();

        Assert.Equal(buscado.Id, Assert.Single(pagina.Elementos).Id);
        Assert.Equal(1, pagina.Total);
    }

    [Fact]
    public async Task Un_cliente_no_encuentra_equipos_de_otra_empresa_aunque_el_codigo_coincida()
    {
        var (propia, propios) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var (_, ajenos) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, propia);
        var http = await api.ClienteComoAsync(cliente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var codigoAjeno = ajenos[0].CodigoQr;
        Assert.Empty(await (await http.GetAsync($"/api/equipos?buscar={codigoAjeno}")).LeerElementosAsync<EquipoDto>());
        Assert.Single(await (await admin.GetAsync($"/api/equipos?buscar={codigoAjeno}")).LeerElementosAsync<EquipoDto>());
        Assert.Single(await (await http.GetAsync($"/api/equipos?buscar={propios[0].CodigoQr}")).LeerElementosAsync<EquipoDto>());
    }

    [Fact]
    public async Task Una_busqueda_vacia_no_filtra()
    {
        var (empresa, _) = await api.Datos.CrearEmpresaConEquiposAsync(2);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var pagina = await (await admin.GetAsync($"/api/equipos?empresaId={empresa.Id}&buscar=%20%20")).LeerAsync<ListaPaginada<EquipoDto>>();

        Assert.Equal(2, pagina.Total);
    }

    [Fact]
    public async Task Una_busqueda_de_mas_de_100_caracteres_se_rechaza()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.GetAsync($"/api/equipos?buscar={new string('A', 101)}");

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("La búsqueda admite hasta 100 caracteres.", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Los_comodines_de_like_se_buscan_como_texto()
    {
        var (empresa, _) = await api.Datos.CrearEmpresaConEquiposAsync(2);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var pagina = await (await admin.GetAsync($"/api/equipos?empresaId={empresa.Id}&buscar=%25")).LeerAsync<ListaPaginada<EquipoDto>>();

        Assert.Equal(0, pagina.Total);
    }
}
