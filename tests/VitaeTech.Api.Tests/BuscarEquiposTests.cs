using System.Net;
using System.Net.Http.Json;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Empresas;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// <c>GET /api/equipos?buscar=</c> (RF-16): el cliente busca por el código VT; el admin, por todo lo que identifica al
/// equipo. Nunca amplía lo visible.
/// </summary>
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

    [Theory]
    [InlineData("código", "qr-")]
    [InlineData("serial", "sér-únic")]
    [InlineData("código interno", "RECEPCION-0")]
    [InlineData("marca", "aÇme")]
    [InlineData("modelo", "PORTATIL X")]
    [InlineData("empresa", "PENALOSA")]
    [InlineData("asignado a", "tesoreria")]
    [InlineData("varias palabras de campos distintos", "tesorería  acme peñalosa")]
    public async Task El_admin_busca_por_todo_lo_que_identifica_al_equipo_sin_mayusculas_ni_tildes(string caso, string buscar)
    {
        var empresa = await CrearEmpresaAsync("Peñalosa e Hijos (ficticia)");
        var buscado = await api.Datos.CrearEquipoAsync(empresa, ajustar: e =>
        {
            e.Marca = "Acmé";
            e.Modelo = "Portátil X9";
            e.Serial = "SER-UNICO";
            e.CodigoInterno = "Recepción-01";
            e.Ficha!.AsignadoA = "Tesorería";
        });
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var pagina = await (await admin.GetAsync($"/api/equipos?empresaId={empresa.Id}&buscar={Uri.EscapeDataString(buscar)}"))
            .LeerAsync<ListaPaginada<EquipoDto>>();

        Assert.True(pagina.Total == 1, $"No encontró por {caso}");
        Assert.Equal(buscado.Id, pagina.Elementos[0].Id);
    }

    [Fact]
    public async Task Con_varias_palabras_el_equipo_debe_tenerlas_todas()
    {
        var (empresa, _) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        Assert.Single(await (await admin.GetAsync($"/api/equipos?empresaId={empresa.Id}&buscar=marca%20modelo")).LeerElementosAsync<EquipoDto>());
        Assert.Empty(await (await admin.GetAsync($"/api/equipos?empresaId={empresa.Id}&buscar=marca%20inexistente")).LeerElementosAsync<EquipoDto>());
    }

    [Fact]
    public async Task Un_cliente_solo_busca_por_codigo_ni_en_sus_propios_equipos_por_asignado_a()
    {
        var (empresa, equipos) = await api.Datos.CrearEmpresaConEquiposAsync(1);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);

        foreach (var texto in new[] { "Área de pruebas", "pruebas", equipos[0].Serial!, "Marca de prueba", empresa.Nombre })
        {
            Assert.Empty(await (await http.GetAsync($"/api/equipos?buscar={Uri.EscapeDataString(texto)}")).LeerElementosAsync<EquipoDto>());
        }
    }

    private async Task<Empresa> CrearEmpresaAsync(string nombre)
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var respuesta = await admin.PostAsJsonAsync("/api/empresas", new { nombre, tipo = "empresa", contacto = "contacto@pruebas.test" });
        return new Empresa { Id = (await respuesta.LeerAsync<EmpresaDto>()).Id, Nombre = nombre, Contacto = "contacto@pruebas.test" };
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
