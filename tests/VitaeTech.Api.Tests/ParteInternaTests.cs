using System.Net;
using System.Net.Http.Json;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Parte interna (RF-12): solo el admin la registra y la ve, y cada cambio es una versión nueva que conserva la anterior
/// (RNF-03). Que el cliente no la reciba por ninguna ruta lo cubre la prueba que recorre todas las rutas.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public class ParteInternaTests(ApiFixture api)
{
    [Fact]
    public async Task Cada_cambio_guarda_una_version_nueva_y_la_anterior_se_conserva()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, DateTimeOffset.UtcNow.AddDays(-2));
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ruta = $"/api/eventos/{servicio.Id}/interno";

        var primera = await admin.PostAsJsonAsync(ruta, new { notas = "  Pidió factura.  ", precio = 150_000, minutosInvertidos = 60 }, Http.Json);
        Assert.Equal(HttpStatusCode.Created, primera.StatusCode);
        var v1 = await primera.LeerAsync<ParteInternaDto>();
        Assert.Equal(1, v1.Version);
        Assert.Equal("Pidió factura.", v1.Notas);
        Assert.Equal(TipoEvento.Servicio, v1.TipoEvento);
        Assert.NotNull(v1.NumeroOrden);
        Assert.Null(v1.MotivoCambio);
        Assert.Equal(api.Datos.Admin.Nombre, v1.AutorNombre);
        Assert.Equal(ruta, primera.Headers.Location!.AbsolutePath);

        var segunda = await admin.PostAsJsonAsync(ruta,
            new { versionActual = 1, notas = "Pidió factura.", precio = 180_000, minutosInvertidos = 90, motivoCambio = "Se cobró también el módulo de RAM." },
            Http.Json);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        Assert.Equal(2, (await segunda.LeerAsync<ParteInternaDto>()).Version);

        var versiones = await (await admin.GetAsync(ruta)).LeerAsync<List<ParteInternaDto>>();
        Assert.Equal([1, 2], versiones.Select(v => v.Version));
        Assert.Equal([150_000L, 180_000L], versiones.Select(v => v.Precio!.Value));
        Assert.Equal("Se cobró también el módulo de RAM.", versiones[1].MotivoCambio);
    }

    [Fact]
    public async Task Las_vigentes_del_equipo_traen_una_por_evento_en_el_orden_de_la_linea_de_vida()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var otro = await api.Datos.CrearEquipoAsync(empresa);
        var antiguo = await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, DateTimeOffset.UtcNow.AddDays(-20));
        var reciente = await api.Datos.CrearServicioAsync(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-1));
        var deOtro = await api.Datos.CrearServicioAsync(otro, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-1));
        await api.Datos.AgregarParteInternaAsync(reciente.Id, null, null, 30);
        await api.Datos.AgregarParteInternaAsync(antiguo.Id, "Primera nota", 100_000, null);
        await api.Datos.AgregarParteInternaAsync(antiguo.Id, "Nota corregida", 120_000, null);
        await api.Datos.AgregarParteInternaAsync(deOtro.Id, "De otro equipo", 1, null);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var vigentes = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/interno")).LeerElementosAsync<ParteInternaDto>();
        var inexistente = await admin.GetAsync($"/api/equipos/{Guid.NewGuid()}/interno");

        Assert.Equal([antiguo.Id, reciente.Id], vigentes.Select(v => v.EventoId));
        Assert.Equal("Nota corregida", vigentes[0].Notas);
        Assert.Equal(2, vigentes[0].Version);
        Assert.Equal(30, vigentes[1].MinutosInvertidos);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task Datos_no_validos_responden_400_y_una_version_desactualizada_409()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-1));
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ruta = $"/api/eventos/{servicio.Id}/interno";

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(ruta, new { notas = "   " }, Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(ruta, new { precio = -1 }, Http.Json)).StatusCode);
        // El precio es un entero en pesos: los decimales no se aceptan.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(ruta, new { precio = 1500.5 }, Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(ruta, new { minutosInvertidos = 100_001 }, Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync(ruta, new { notas = "Clave del BIOS: contraseña: 1234" }, Http.Json)).StatusCode);
        var sinPrevia = await admin.PostAsJsonAsync(ruta, new { versionActual = 1, precio = 10, motivoCambio = "Corrijo el precio." }, Http.Json);
        Assert.Equal(HttpStatusCode.Conflict, sinPrevia.StatusCode);
        Assert.Contains("aún no tiene parte interna", await sinPrevia.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.PostAsJsonAsync($"/api/eventos/{Guid.NewGuid()}/interno", new { precio = 10 }, Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/eventos/{Guid.NewGuid()}/interno")).StatusCode);

        await api.Datos.AgregarParteInternaAsync(servicio.Id, null, 10, null);
        await api.Datos.AgregarParteInternaAsync(servicio.Id, null, 20, null);
        var sinMotivo = await admin.PostAsJsonAsync(ruta, new { versionActual = 2, precio = 30 }, Http.Json);
        var desactualizada = await admin.PostAsJsonAsync(ruta, new { versionActual = 1, precio = 30, motivoCambio = "Corrijo el precio." }, Http.Json);
        var vacia = await admin.PostAsJsonAsync(ruta, new { precio = 30 }, Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, desactualizada.StatusCode);
        Assert.Contains("La versión vigente es la 2", await desactualizada.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, vacia.StatusCode);
        var versiones = await (await admin.GetAsync(ruta)).LeerAsync<List<ParteInternaDto>>();
        Assert.Equal([1, 2], versiones.Select(v => v.Version));
    }

    /// <summary>Las dos leen que no hay versión y llegan juntas a insertar la 1: el índice único deja pasar una sola.</summary>
    [Fact]
    public async Task Dos_versiones_a_la_vez_una_gana_y_la_otra_recibe_409()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-1));
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ruta = $"/api/eventos/{servicio.Id}/interno";

        api.Barrera.ArmarParaComando(sql => sql.Contains("INSERT INTO evento_interno ", StringComparison.Ordinal), participantes: 2);
        var respuestas = await Task.WhenAll(
            admin.PostAsJsonAsync(ruta, new { precio = 100 }, Http.Json),
            admin.PostAsJsonAsync(ruta, new { precio = 200 }, Http.Json));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).Order());
        Assert.Contains("La versión vigente es la 1",
            await respuestas.Single(r => r.StatusCode == HttpStatusCode.Conflict).Content.ReadAsStringAsync());
        Assert.Single(await (await admin.GetAsync(ruta)).LeerAsync<List<ParteInternaDto>>());
    }

    [Fact]
    public async Task El_cliente_no_registra_ni_consulta_la_parte_interna_ni_de_sus_propios_equipos()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-1));
        await api.Datos.AgregarParteInternaAsync(servicio.Id, "Nota", 10, null);
        var http = await api.ClienteComoAsync(cliente);

        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"/api/equipos/{equipo.Id}/interno")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"/api/eventos/{servicio.Id}/interno")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await http.PostAsJsonAsync($"/api/eventos/{servicio.Id}/interno", new { versionActual = 1, precio = 0, motivoCambio = "Gratis" }, Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.ClienteAnonimo().GetAsync($"/api/equipos/{equipo.Id}/interno")).StatusCode);
    }
}
