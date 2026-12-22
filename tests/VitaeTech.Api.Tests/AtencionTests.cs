using System.Net;
using System.Net.Http.Json;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>RF-15 (último servicio en la lista) y RF-18 (servicios en curso y equipos sin servicio en más de seis meses).</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class AtencionTests(ApiFixture api)
{
    private static readonly DateTimeOffset _ahora = DateTimeOffset.UtcNow;

    private async Task<ListaPaginada<EquipoDto>> ListarAsync(HttpClient http, Empresa empresa, string filtros = "") =>
        await (await http.GetAsync($"/api/equipos?tamano=100&empresaId={empresa.Id}{filtros}")).LeerAsync<ListaPaginada<EquipoDto>>();

    private Task<Equipo> EquipoAsync(Empresa empresa, DateTimeOffset alta, EstadoEquipo estado = EstadoEquipo.Activo) =>
        api.Datos.CrearEquipoAsync(empresa, estado, ajustar: e => e.RegistradoEn = alta);

    private static void Igual(DateTimeOffset esperada, DateTimeOffset obtenida) =>
        Assert.Equal(esperada, obtenida, TimeSpan.FromMilliseconds(1));

    [Theory]
    [InlineData(Rol.Admin)]
    [InlineData(Rol.Cliente)]
    public async Task La_lista_trae_el_ultimo_servicio_de_cada_equipo_o_dice_que_no_tuvo(Rol rol)
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var usuario = await api.Datos.CrearUsuarioAsync(rol);
        if (rol == Rol.Cliente)
        {
            await api.Datos.AsignarAsync(usuario, empresa);
        }

        var sinServicios = await EquipoAsync(empresa, _ahora);
        // El más reciente se registró primero: manda la fecha de entrega, no el orden de registro.
        var entregado = await EquipoAsync(empresa, _ahora);
        await api.Datos.CrearServicioAsync(entregado, Etapa.Entrega, _ahora.AddDays(-10));
        await api.Datos.CrearServicioAsync(entregado, Etapa.Entrega, _ahora.AddDays(-90));
        // Uno abierto manda sobre los entregados, aunque haya empezado antes.
        var abierto = await EquipoAsync(empresa, _ahora);
        await api.Datos.CrearServicioAsync(abierto, Etapa.Diagnostico, _ahora.AddDays(-20));
        await api.Datos.CrearServicioAsync(abierto, Etapa.Entrega, _ahora.AddDays(-5));

        var cliente = await api.ClienteComoAsync(usuario);
        var lista = (await ListarAsync(cliente, empresa)).Elementos.ToDictionary(e => e.Id);

        Assert.Null(lista[sinServicios.Id].UltimoServicio);
        Assert.Equal(Etapa.Entrega, lista[entregado.Id].UltimoServicio!.Etapa);
        Igual(_ahora.AddDays(-10).AddHours((int)Etapa.Entrega), lista[entregado.Id].UltimoServicio!.Fecha);
        Assert.Equal(Etapa.Diagnostico, lista[abierto.Id].UltimoServicio!.Etapa);
        var servicio = await (await cliente.GetAsync($"/api/servicios/{lista[abierto.Id].UltimoServicio!.Id}")).LeerAsync<ServicioDto>();
        Assert.Equal(abierto.Id, servicio.EquipoId);
        Igual(_ahora.AddDays(-20), lista[abierto.Id].UltimoServicio!.Fecha);
    }

    [Fact]
    public async Task Si_se_corrige_la_fecha_de_entrega_manda_la_corregida()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await EquipoAsync(empresa, _ahora.AddYears(-2));
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, _ahora.AddMonths(-12));
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        Assert.Single((await ListarAsync(admin, empresa, "&atencion=sin_servicio")).Elementos);

        var nueva = _ahora.AddDays(-3);
        (await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/correcciones",
            new { motivo = "La entrega fue la semana pasada.", etapa = new { servicioId = servicio.Id, etapa = "entrega", fecha = nueva } },
            Http.Json)).EnsureSuccessStatusCode();

        Igual(nueva, Assert.Single((await ListarAsync(admin, empresa)).Elementos).UltimoServicio!.Fecha);
        Assert.Empty((await ListarAsync(admin, empresa, "&atencion=sin_servicio")).Elementos);
    }

    [Fact]
    public async Task Sin_servicio_trae_solo_activos_sin_servicio_abierto_con_mas_de_seis_meses_el_mas_antiguo_primero()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var limite = _ahora.AddMonths(-6);

        // Entran: última entrega vieja, o alta vieja si nunca tuvo servicio.
        var entregaVieja = await EquipoAsync(empresa, _ahora.AddYears(-3));
        await api.Datos.CrearServicioAsync(entregaVieja, Etapa.Entrega, limite.AddDays(-30));
        var altaVieja = await EquipoAsync(empresa, limite.AddDays(-1));

        // No entran.
        await EquipoAsync(empresa, limite.AddDays(1));
        var entregaReciente = await EquipoAsync(empresa, _ahora.AddYears(-3));
        await api.Datos.CrearServicioAsync(entregaReciente, Etapa.Entrega, _ahora.AddYears(-2));
        await api.Datos.CrearServicioAsync(entregaReciente, Etapa.Entrega, limite.AddDays(1));
        var conAbierto = await EquipoAsync(empresa, _ahora.AddYears(-3));
        await api.Datos.CrearServicioAsync(conAbierto, Etapa.Entrega, _ahora.AddYears(-2));
        await api.Datos.CrearServicioAsync(conAbierto, Etapa.Tratamiento, _ahora.AddMonths(-8));
        await EquipoAsync(empresa, _ahora.AddYears(-3), EstadoEquipo.Pendiente);
        await EquipoAsync(empresa, _ahora.AddYears(-3), EstadoEquipo.DeBaja);
        await EquipoAsync(empresa, _ahora.AddYears(-3), EstadoEquipo.Rechazado);

        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var lista = await ListarAsync(admin, empresa, "&atencion=sin_servicio");

        Assert.Equal([entregaVieja.Id, altaVieja.Id], lista.Elementos.Select(e => e.Id));
        Assert.Equal(2, lista.Total);
        Assert.Equal([conAbierto.Id], (await ListarAsync(admin, empresa, "&atencion=en_curso")).Elementos.Select(e => e.Id));
    }

    [Fact]
    public async Task En_curso_empieza_por_el_que_lleva_mas_tiempo()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var nuevo = await EquipoAsync(empresa, _ahora);
        await api.Datos.CrearServicioAsync(nuevo, Etapa.Ingreso, _ahora.AddDays(-1));
        var viejo = await EquipoAsync(empresa, _ahora);
        await api.Datos.CrearServicioAsync(viejo, Etapa.Tratamiento, _ahora.AddDays(-9));
        await api.Datos.CrearServicioAsync(await EquipoAsync(empresa, _ahora), Etapa.Entrega, _ahora.AddDays(-30));

        var lista = await ListarAsync(await api.ClienteComoAsync(api.Datos.Admin), empresa, "&atencion=en_curso");

        Assert.Equal([viejo.Id, nuevo.Id], lista.Elementos.Select(e => e.Id));
    }

    [Theory]
    [InlineData("en_curso")]
    [InlineData("sin_servicio")]
    public async Task Los_filtros_de_atencion_no_amplian_lo_que_ve_un_cliente(string atencion)
    {
        var ajena = await api.Datos.CrearEmpresaAsync();
        var equipo = await EquipoAsync(ajena, _ahora.AddYears(-2));
        if (atencion == "en_curso")
        {
            await api.Datos.CrearServicioAsync(equipo);
        }

        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, await api.Datos.CrearEmpresaAsync());

        var http = await api.ClienteComoAsync(cliente);
        Assert.Equal(0, (await (await http.GetAsync($"/api/equipos?atencion={atencion}")).LeerAsync<ListaPaginada<EquipoDto>>()).Total);
        Assert.Single((await ListarAsync(await api.ClienteComoAsync(api.Datos.Admin), ajena, $"&atencion={atencion}")).Elementos);
    }

    [Fact]
    public async Task Los_valores_de_la_url_son_los_mismos_del_json_y_uno_desconocido_responde_400()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var deBaja = await EquipoAsync(empresa, _ahora, EstadoEquipo.DeBaja);
        await EquipoAsync(empresa, _ahora);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        Assert.Equal(deBaja.Id, Assert.Single((await ListarAsync(admin, empresa, "&estado=de_baja")).Elementos).Id);
        var invalida = await admin.GetAsync("/api/equipos?estado=cualquiera");
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
        Assert.Contains("pendiente, activo, de_baja, rechazado", await invalida.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("&atencion=en_curso")]
    [InlineData("&atencion=sin_servicio")]
    [InlineData("&buscar=prueba")]
    public async Task La_lista_hace_las_mismas_consultas_con_uno_que_con_muchos_equipos(string filtros)
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var pocos = await EmpresaConAsync(1);
        var muchos = await EmpresaConAsync(8);

        var conPocos = await api.Comandos.ContarAsync(() => ListarAsync(admin, pocos, filtros));
        var conMuchos = await api.Comandos.ContarAsync(() => ListarAsync(admin, muchos, filtros));

        // El total, la página y los últimos servicios de esa página; la sesión puede sumar una.
        Assert.Equal(conPocos, conMuchos);
        Assert.InRange(conMuchos, 3, 4);

        async Task<Empresa> EmpresaConAsync(int cantidad)
        {
            var empresa = await api.Datos.CrearEmpresaAsync();
            for (var i = 0; i < cantidad; i++)
            {
                await api.Datos.CrearServicioAsync(await EquipoAsync(empresa, _ahora.AddYears(-2)), Etapa.Entrega, _ahora.AddYears(-1));
                await api.Datos.CrearServicioAsync(await EquipoAsync(empresa, _ahora));
            }

            return empresa;
        }
    }
}
