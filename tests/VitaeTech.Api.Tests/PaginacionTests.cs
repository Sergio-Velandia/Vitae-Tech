using System.Net;
using System.Text.Json;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Empresas;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;
using VitaeTech.Api.Usuarios;

namespace VitaeTech.Api.Tests;

/// <summary>Los listados van por páginas: <c>?pagina&amp;tamano</c> (máximo 100) y responden {elementos, pagina, tamano, total}.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class PaginacionTests(ApiFixture api)
{
    [Fact]
    public async Task Las_paginas_recorren_todos_los_equipos_sin_repetir_ni_saltar()
    {
        var (empresa, equipos) = await api.Datos.CrearEmpresaConEquiposAsync(5);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var paginas = new List<ListaPaginada<EquipoDto>>();
        for (var pagina = 1; pagina <= 4; pagina++)
        {
            paginas.Add(await (await admin.GetAsync($"/api/equipos?empresaId={empresa.Id}&pagina={pagina}&tamano=2"))
                .LeerAsync<ListaPaginada<EquipoDto>>());
        }

        Assert.Equal([2, 2, 1, 0], paginas.Select(p => p.Elementos.Count));
        Assert.All(paginas, p => Assert.Equal(5, p.Total));
        Assert.All(paginas, p => Assert.Equal(2, p.Tamano));
        Assert.Equal([1, 2, 3, 4], paginas.Select(p => p.Pagina));

        // En orden por código VT, cada equipo exactamente una vez.
        var recorridos = paginas.SelectMany(p => p.Elementos).Select(e => e.CodigoQr).ToList();
        Assert.Equal(equipos.Select(e => e.CodigoQr).Order(StringComparer.Ordinal), recorridos);
    }

    [Fact]
    public async Task Sin_parametros_es_la_pagina_1_de_20()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var equipos = await (await admin.GetAsync("/api/equipos")).LeerAsync<ListaPaginada<EquipoDto>>();
        var empresas = await (await admin.GetAsync("/api/empresas")).LeerAsync<ListaPaginada<EmpresaDto>>();
        var usuarios = await (await admin.GetAsync("/api/usuarios")).LeerAsync<ListaPaginada<UsuarioDto>>();

        Assert.All([(equipos.Pagina, equipos.Tamano), (empresas.Pagina, empresas.Tamano), (usuarios.Pagina, usuarios.Tamano)],
            p => Assert.Equal((1, 20), p));
        Assert.InRange(equipos.Elementos.Count, 0, 20);
        Assert.True(empresas.Total >= empresas.Elementos.Count);
    }

    [Theory]
    [InlineData("/api/empresas")]
    [InlineData("/api/usuarios")]
    public async Task Empresas_y_usuarios_tambien_van_por_paginas(string ruta)
    {
        await api.Datos.CrearEmpresaAsync();
        await api.Datos.CrearUsuarioAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var primera = await (await admin.GetAsync($"{ruta}?tamano=1")).LeerAsync<ListaPaginada<JsonElement>>();
        var segunda = await (await admin.GetAsync($"{ruta}?tamano=1&pagina=2")).LeerAsync<ListaPaginada<JsonElement>>();

        Assert.Single(primera.Elementos);
        Assert.Single(segunda.Elementos);
        Assert.True(primera.Total >= 2);
        Assert.NotEqual(primera.Elementos[0].GetProperty("id").GetGuid(), segunda.Elementos[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task El_total_de_un_cliente_cuenta_solo_lo_que_puede_ver()
    {
        var (empresa, _) = await api.Datos.CrearEmpresaConEquiposAsync(3);
        await api.Datos.CrearEmpresaConEquiposAsync(4);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);

        var pagina = await (await http.GetAsync("/api/equipos?tamano=2")).LeerAsync<ListaPaginada<EquipoDto>>();

        Assert.Equal(3, pagina.Total);
        Assert.Equal(2, pagina.Elementos.Count);
        Assert.All(pagina.Elementos, e => Assert.Equal(empresa.Id, e.EmpresaId));
    }

    [Theory]
    [InlineData("pagina=0", "La página empieza en 1.")]
    [InlineData("pagina=-3", "La página empieza en 1.")]
    [InlineData("tamano=0", "El tamaño de página va de 1 a 100.")]
    [InlineData("tamano=101", "El tamaño de página va de 1 a 100.")]
    [InlineData("tamano=muchos", "tamano")]
    public async Task Pagina_o_tamano_fuera_de_rango_responden_400(string consulta, string mensaje)
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        foreach (var ruta in new[] { "/api/equipos", "/api/empresas", "/api/usuarios" })
        {
            var respuesta = await admin.GetAsync($"{ruta}?{consulta}");
            Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
            Assert.Contains(mensaje, await respuesta.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Swagger_documenta_pagina_y_tamano()
    {
        var documento = await (await api.ClienteAnonimo().GetAsync("/swagger/v1/swagger.json")).LeerAsync<JsonElement>();

        foreach (var ruta in new[] { "/api/equipos", "/api/empresas", "/api/usuarios" })
        {
            var parametros = documento.GetProperty("paths").GetProperty(ruta).GetProperty("get").GetProperty("parameters")
                .EnumerateArray().Select(p => p.GetProperty("name").GetString()).ToList();
            Assert.Contains("pagina", parametros);
            Assert.Contains("tamano", parametros);
        }
    }
}
