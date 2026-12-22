using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Servicios por etapas (RF-10), cambios de componente con actualización de la ficha (RF-11), el primer servicio que
/// abre la confirmación y la línea de vida paginada (RF-14).
/// </summary>
[Collection(ColeccionApi.Nombre)]
public class ServiciosTests(ApiFixture api)
{
    private const string LoQueBusca = "El equipo está lento y se apaga solo (prueba).";

    private static object Diagnostico(DateTimeOffset? fecha = null) => new
    {
        fecha,
        diagnostico = "Memoria RAM insuficiente para el uso diario.",
        solucionPropuesta = "Ampliar la memoria RAM a 16 GB.",
    };

    private static Dictionary<string, object?> Tratamiento(params object[] cambios) => new()
    {
        ["loQueSeHizo"] = "Se instaló un segundo módulo de memoria.",
        ["motivo"] = "El equipo usaba toda la memoria con el programa contable.",
        ["cambios"] = cambios,
    };

    private static object CambioRam(int gb = 16) => new
    {
        clase = "hardware",
        componente = "Memoria RAM",
        antes = "8 GB",
        despues = $"{gb} GB",
        campoFicha = "ram_gb",
        valorFicha = gb.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    private async Task<(Empresa Empresa, Equipo Equipo, HttpClient Admin)> EquipoActivoAsync()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        return (empresa, equipo, await api.ClienteComoAsync(api.Datos.Admin));
    }

    [Fact]
    public async Task Un_servicio_recorre_sus_cuatro_etapas_y_el_cambio_actualiza_la_ficha()
    {
        var (_, equipo, admin) = await EquipoActivoAsync();

        var abierto = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", new { loQueBuscaCliente = LoQueBusca }, Http.Json);
        Assert.Equal(HttpStatusCode.Created, abierto.StatusCode);
        var servicio = await abierto.LeerAsync<ServicioDto>();
        Assert.Equal(abierto.Headers.Location!.AbsolutePath, $"/api/servicios/{servicio.Id}");
        Assert.Equal(Etapa.Ingreso, servicio.EtapaActual);
        Assert.False(servicio.Entregado);
        Assert.True(servicio.NumeroOrden > 0);
        Assert.Equal(api.Datos.Admin.Nombre, servicio.AutorNombre);
        var etapas = $"/api/servicios/{servicio.Id}/etapas";

        var diagnostico = await admin.PostAsJsonAsync(etapas, new { diagnostico = Diagnostico() }, Http.Json);
        Assert.Equal(Etapa.Diagnostico, (await diagnostico.LeerAsync<ServicioDto>()).EtapaActual);

        var tratamiento = await admin.PostAsJsonAsync(etapas, new { tratamiento = Tratamiento(CambioRam()) }, Http.Json);
        var tratado = await tratamiento.LeerAsync<ServicioDto>();
        var cambio = Assert.Single(tratado.Cambios);
        Assert.Equal(CampoFicha.RamGb, cambio.CampoFicha);
        Assert.Equal(servicio.NumeroOrden, cambio.NumeroOrden);

        var entrega = await admin.PostAsJsonAsync(etapas, new { entrega = new { observacion = "Lo recibió la persona encargada." } }, Http.Json);
        var entregado = await entrega.LeerAsync<ServicioDto>();
        Assert.True(entregado.Entregado);
        Assert.Equal([Etapa.Ingreso, Etapa.Diagnostico, Etapa.Tratamiento, Etapa.Entrega], entregado.Etapas.Select(e => e.Etapa));
        Assert.Equal("Ampliar la memoria RAM a 16 GB.", entregado.Etapas[1].SolucionPropuesta);
        Assert.Equal("Se instaló un segundo módulo de memoria.", entregado.Etapas[2].LoQueSeHizo);

        // RF-11: la ficha queda al día y el cambio es un evento más de la línea de vida.
        var visto = await (await admin.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal(16, visto.Ficha!.RamGb);
        var historial = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Equal([TipoEvento.Alta, TipoEvento.Servicio, TipoEvento.CambioComponente], historial.Select(e => e.Tipo));
        Assert.Equal("8 GB", historial[2].Cambio!.Antes);
        Assert.True(historial[1].Servicio!.Entregado);

        // Entregado, ya no admite etapas; y el equipo puede abrir otro servicio.
        var otraEntrega = await admin.PostAsJsonAsync(etapas, new { entrega = new { } }, Http.Json);
        Assert.Equal(HttpStatusCode.Conflict, otraEntrega.StatusCode);
        Assert.Contains("ya se entregó", await otraEntrega.Content.ReadAsStringAsync());
        var otro = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", new { loQueBuscaCliente = LoQueBusca }, Http.Json);
        Assert.Equal(HttpStatusCode.Created, otro.StatusCode);
        Assert.True((await otro.LeerAsync<ServicioDto>()).NumeroOrden > servicio.NumeroOrden);
    }

    [Fact]
    public async Task Un_servicio_ya_terminado_se_registra_completo_en_una_sola_peticion()
    {
        var (_, equipo, admin) = await EquipoActivoAsync();
        var inicio = DateTimeOffset.UtcNow.AddDays(-3);
        // Un servicio abierto no impide registrar uno que ya se entregó.
        await api.Datos.CrearServicioAsync(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-1));

        var respuesta = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", new
        {
            loQueBuscaCliente = LoQueBusca,
            fecha = inicio,
            diagnostico = Diagnostico(inicio.AddHours(1)),
            tratamiento = Tratamiento(CambioRam(32)).Con("fecha", inicio.AddDays(1)),
            entrega = new { fecha = inicio.AddDays(2) },
        }, Http.Json);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var servicio = await respuesta.LeerAsync<ServicioDto>();
        Assert.True(servicio.Entregado);
        Assert.Equal(inicio, servicio.Fecha, TimeSpan.FromMilliseconds(1));
        Assert.Equal(inicio.AddDays(2), servicio.Etapas[3].Fecha, TimeSpan.FromMilliseconds(1));
        var visto = await (await admin.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal(32, visto.Ficha!.RamGb);
    }

    [Fact]
    public async Task Las_etapas_van_en_orden_una_por_peticion_y_sin_saltos()
    {
        var (_, equipo, admin) = await EquipoActivoAsync();
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddDays(-1));
        var etapas = $"/api/servicios/{servicio.Id}/etapas";

        var salto = await admin.PostAsJsonAsync(etapas, new { tratamiento = Tratamiento() }, Http.Json);
        var dos = await admin.PostAsJsonAsync(etapas, new { diagnostico = Diagnostico(), tratamiento = Tratamiento() }, Http.Json);
        var ninguna = await admin.PostAsJsonAsync(etapas, new { }, Http.Json);
        var inexistente = await admin.PostAsJsonAsync($"/api/servicios/{Guid.NewGuid()}/etapas", new { diagnostico = Diagnostico() }, Http.Json);
        // Al abrir, las etapas deben ser contiguas: no hay tratamiento sin diagnóstico.
        var hueco = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios",
            new { loQueBuscaCliente = LoQueBusca, tratamiento = Tratamiento(), entrega = new { } }, Http.Json);

        Assert.Equal(HttpStatusCode.Conflict, salto.StatusCode);
        var detalleSalto = (await salto.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json))!.Detail;
        Assert.Contains("la etapa que sigue es", detalleSalto);
        Assert.Contains("diagnostico", detalleSalto);
        Assert.Equal(HttpStatusCode.BadRequest, dos.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ninguna.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, hueco.StatusCode);

        var visto = await (await admin.GetAsync($"/api/servicios/{servicio.Id}")).LeerAsync<ServicioDto>();
        Assert.Equal(Etapa.Ingreso, Assert.Single(visto.Etapas).Etapa);
    }

    [Fact]
    public async Task Las_fechas_no_pueden_ir_al_futuro_ni_antes_de_la_etapa_previa()
    {
        var (_, equipo, admin) = await EquipoActivoAsync();
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-2));
        var etapas = $"/api/servicios/{servicio.Id}/etapas";

        var futura = await admin.PostAsJsonAsync(etapas, new { diagnostico = Diagnostico(DateTimeOffset.UtcNow.AddDays(1)) }, Http.Json);
        var anterior = await admin.PostAsJsonAsync(etapas, new { diagnostico = Diagnostico(DateTimeOffset.UtcNow.AddHours(-3)) }, Http.Json);
        var aperturaFutura = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios",
            new { loQueBuscaCliente = LoQueBusca, fecha = DateTimeOffset.UtcNow.AddDays(1), entrega = (object?)null }, Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, futura.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, anterior.StatusCode);
        Assert.Contains("anterior a la de la etapa previa", await anterior.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, aperturaFutura.StatusCode);
    }

    [Fact]
    public async Task Un_equipo_tiene_como_maximo_un_servicio_abierto_y_solo_si_esta_activo()
    {
        var (empresa, equipo, admin) = await EquipoActivoAsync();
        var pendiente = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente);
        var deBaja = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.DeBaja);
        var cuerpo = new { loQueBuscaCliente = LoQueBusca };

        var primero = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", cuerpo, Http.Json);
        var segundo = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", cuerpo, Http.Json);
        var enPendiente = await admin.PostAsJsonAsync($"/api/equipos/{pendiente.Id}/servicios", cuerpo, Http.Json);
        var enBaja = await admin.PostAsJsonAsync($"/api/equipos/{deBaja.Id}/servicios", cuerpo, Http.Json);
        var inexistente = await admin.PostAsJsonAsync($"/api/equipos/{Guid.NewGuid()}/servicios", cuerpo, Http.Json);

        Assert.Equal(HttpStatusCode.Created, primero.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, segundo.StatusCode);
        Assert.Contains("ya tiene un servicio abierto", await segundo.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, enPendiente.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, enBaja.StatusCode);
        Assert.Contains("de_baja", await enBaja.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    /// <summary>
    /// Dos aperturas a la vez: las dos pasan la revisión previa (no hay servicio abierto) y llegan juntas a insertar.
    /// La base las serializa al confirmar; una gana y la otra recibe 409.
    /// </summary>
    [Fact]
    public async Task Dos_aperturas_a_la_vez_dejan_un_solo_servicio_abierto()
    {
        var (_, equipo, admin) = await EquipoActivoAsync();
        var cuerpo = new { loQueBuscaCliente = LoQueBusca };

        api.Barrera.ArmarParaComando(sql => sql.Contains("INSERT INTO servicio ", StringComparison.Ordinal), participantes: 2);
        var respuestas = await Task.WhenAll(
            admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", cuerpo, Http.Json),
            admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", cuerpo, Http.Json));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).Order());
        Assert.Contains("ya tiene un servicio abierto",
            await respuestas.Single(r => r.StatusCode == HttpStatusCode.Conflict).Content.ReadAsStringAsync());
        var historial = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Single(historial, e => e.Tipo == TipoEvento.Servicio);
    }

    [Fact]
    public async Task Dos_diagnosticos_a_la_vez_registran_uno_solo()
    {
        var (_, equipo, admin) = await EquipoActivoAsync();
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-1));
        var etapas = $"/api/servicios/{servicio.Id}/etapas";

        api.Barrera.ArmarParaComando(sql => sql.Contains("INSERT INTO etapa_servicio ", StringComparison.Ordinal), participantes: 2);
        var respuestas = await Task.WhenAll(
            admin.PostAsJsonAsync(etapas, new { diagnostico = Diagnostico() }, Http.Json),
            admin.PostAsJsonAsync(etapas, new { diagnostico = Diagnostico() }, Http.Json));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).Order());
        Assert.Contains("Alguien registró esta etapa al mismo tiempo",
            await respuestas.Single(r => r.StatusCode == HttpStatusCode.Conflict).Content.ReadAsStringAsync());
        var visto = await (await admin.GetAsync($"/api/servicios/{servicio.Id}")).LeerAsync<ServicioDto>();
        Assert.Equal([Etapa.Ingreso, Etapa.Diagnostico], visto.Etapas.Select(e => e.Etapa));
    }

    [Fact]
    public async Task Los_cambios_validan_la_ficha_y_los_equipos_relacionados()
    {
        var (empresa, equipo, admin) = await EquipoActivoAsync();
        var donante = await api.Datos.CrearEquipoAsync(empresa);
        var ajeno = await api.Datos.CrearEquipoAsync(await api.Datos.CrearEmpresaAsync());
        var sinFicha = await api.Datos.CrearEquipoAsync(empresa, conFicha: false);
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Diagnostico, DateTimeOffset.UtcNow.AddDays(-1));
        var servicioSinFicha = await api.Datos.CrearServicioAsync(sinFicha, Etapa.Diagnostico, DateTimeOffset.UtcNow.AddDays(-1));
        var etapas = $"/api/servicios/{servicio.Id}/etapas";
        object Cambio(object? origen = null, string? campo = null, string? valor = null) => new
        {
            clase = "hardware",
            componente = "Disco",
            despues = "SSD de 512 GB",
            campoFicha = campo,
            valorFicha = valor,
            equipoOrigenId = origen,
        };

        var origenAjeno = await admin.PostAsJsonAsync(etapas, new { tratamiento = Tratamiento(Cambio(ajeno.Id)) }, Http.Json);
        var origenPropio = await admin.PostAsJsonAsync(etapas, new { tratamiento = Tratamiento(Cambio(equipo.Id)) }, Http.Json);
        var ramInvalida = await admin.PostAsJsonAsync(etapas, new { tratamiento = Tratamiento(Cambio(campo: "ram_gb", valor: "mucha")) }, Http.Json);
        var campoSinValor = await admin.PostAsJsonAsync(etapas, new { tratamiento = Tratamiento(Cambio(campo: "ram_gb")) }, Http.Json);
        var sinAntesNiDespues = await admin.PostAsJsonAsync(etapas,
            new { tratamiento = Tratamiento(new { clase = "software", componente = "Antivirus" }) }, Http.Json);
        var fichaInexistente = await admin.PostAsJsonAsync($"/api/servicios/{servicioSinFicha.Id}/etapas",
            new { tratamiento = Tratamiento(Cambio(campo: "almacenamiento_gb", valor: "512")) }, Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, origenAjeno.StatusCode);
        Assert.Contains("misma empresa", await origenAjeno.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, origenPropio.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ramInvalida.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, campoSinValor.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, sinAntesNiDespues.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, fichaInexistente.StatusCode);
        Assert.Contains("no tiene ficha técnica", await fichaInexistente.Content.ReadAsStringAsync());

        // Con un donante de la misma empresa sí se registra, y el cambio guarda su código VT.
        var valido = await admin.PostAsJsonAsync(etapas,
            new { tratamiento = Tratamiento(Cambio(donante.Id, "almacenamiento_gb", "512")) }, Http.Json);
        var cambio = Assert.Single((await valido.LeerAsync<ServicioDto>()).Cambios);
        Assert.Equal(donante.CodigoQr, cambio.EquipoOrigenCodigo);
        var visto = await (await admin.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal(512, visto.Ficha!.AlmacenamientoGb);
    }

    [Fact]
    public async Task Una_pieza_que_pasa_de_un_equipo_a_otro_queda_en_los_dos_historiales()
    {
        var (empresa, equipo, admin) = await EquipoActivoAsync();
        var donante = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.DeBaja);
        var receptor = await api.Datos.CrearEquipoAsync(empresa);
        var ajenoAlCambio = await api.Datos.CrearEquipoAsync(empresa);
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Diagnostico, DateTimeOffset.UtcNow.AddDays(-1));
        var respuesta = await admin.PostAsJsonAsync($"/api/servicios/{servicio.Id}/etapas", new
        {
            tratamiento = Tratamiento(new
            {
                clase = "hardware",
                componente = "Disco",
                antes = "HDD de 500 GB",
                despues = "SSD de 512 GB",
                equipoOrigenId = donante.Id,
                equipoDestinoId = receptor.Id,
            }),
        }, Http.Json);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);

        foreach (var http in new[] { admin, await api.ClienteComoAsync(cliente) })
        {
            var propio = Assert.Single(await CambiosAsync(http, equipo.Id));
            var enDonante = Assert.Single(await CambiosAsync(http, donante.Id));
            var enReceptor = Assert.Single(await CambiosAsync(http, receptor.Id));

            Assert.Equal(propio, enDonante);
            Assert.Equal(propio, enReceptor);
            Assert.Equal((equipo.CodigoQr, donante.CodigoQr, receptor.CodigoQr),
                (propio.EquipoCodigo, propio.EquipoOrigenCodigo, propio.EquipoDestinoCodigo));
            Assert.Empty(await CambiosAsync(http, ajenoAlCambio.Id));
        }

        var pdfDonante = Pdf.Texto(await admin.GetByteArrayAsync($"/api/equipos/{donante.Id}/historial.pdf"));
        Assert.Contains("Pieza que salió de este equipo", pdfDonante);
        Assert.Contains("SSD de 512 GB", pdfDonante);
        Assert.DoesNotContain("HDD de 500 GB", pdfDonante);
        var pdfReceptor = Pdf.Texto(await admin.GetByteArrayAsync($"/api/equipos/{receptor.Id}/historial.pdf"));
        Assert.Contains("Pieza que llegó de otro equipo", pdfReceptor);
        Assert.Contains("HDD de 500 GB", pdfReceptor);
        Assert.DoesNotContain("SSD de 512 GB", pdfReceptor);
    }

    private static async Task<List<CambioDto>> CambiosAsync(HttpClient http, Guid equipoId)
    {
        var historial = await (await http.GetAsync($"/api/equipos/{equipoId}/historial")).LeerAsync<ListaPaginada<EventoHistorialDto>>();
        return [.. historial.Elementos.Select(e => e.Cambio).OfType<CambioDto>()];
    }

    [Fact]
    public async Task Los_textos_del_servicio_rechazan_secretos()
    {
        var (_, equipo, admin) = await EquipoActivoAsync();

        var respuesta = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios",
            new { loQueBuscaCliente = "Activar Windows con la clave XXXXX-XXXXX-XXXXX-XXXXX-XXXXX" }, Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task El_cliente_consulta_los_servicios_de_sus_empresas_pero_no_los_registra()
    {
        var (empresa, equipo, _) = await EquipoActivoAsync();
        var ajeno = await api.Datos.CrearEquipoAsync(await api.Datos.CrearEmpresaAsync());
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);
        var propio = await api.Datos.CrearServicioAsync(equipo, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-1));
        var deOtro = await api.Datos.CrearServicioAsync(ajeno, Etapa.Ingreso, DateTimeOffset.UtcNow.AddHours(-1));

        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/servicios/{propio.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/equipos/{equipo.Id}/historial")).StatusCode);
        // Lo de otra empresa responde 404, igual que lo inexistente: no se revela que existe.
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/servicios/{deOtro.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/{ajeno.Id}/historial")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/servicios/{Guid.NewGuid()}")).StatusCode);

        var abrir = await http.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", new { loQueBuscaCliente = LoQueBusca }, Http.Json);
        var avanzar = await http.PostAsJsonAsync($"/api/servicios/{propio.Id}/etapas", new { diagnostico = Diagnostico() }, Http.Json);
        Assert.Equal(HttpStatusCode.Forbidden, abrir.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, avanzar.StatusCode);
    }

    [Fact]
    public async Task Confirmar_un_equipo_exige_lo_que_busca_el_cliente_y_abre_su_primer_servicio()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var pendiente = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ruta = $"/api/equipos/{pendiente.Id}/confirmacion";

        var sinCuerpo = await admin.PostAsync(ruta, JsonContent.Create<object?>(null, options: Http.Json));
        var vacio = await admin.PostAsJsonAsync(ruta, new { }, Http.Json);
        var corto = await admin.PostAsJsonAsync(ruta, new { loQueBuscaCliente = "ok" }, Http.Json);
        Assert.Equal(HttpStatusCode.BadRequest, sinCuerpo.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, vacio.StatusCode);
        Assert.Contains("abre el primer servicio", await vacio.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, corto.StatusCode);

        var confirmado = await admin.PostAsJsonAsync(ruta, new { loQueBuscaCliente = LoQueBusca }, Http.Json);
        Assert.Equal(HttpStatusCode.OK, confirmado.StatusCode);
        var historial = await (await admin.GetAsync($"/api/equipos/{pendiente.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Equal([TipoEvento.Alta, TipoEvento.Confirmacion, TipoEvento.Servicio], historial.Select(e => e.Tipo));
        var servicio = historial[2].Servicio!;
        Assert.Equal(LoQueBusca, servicio.LoQueBuscaCliente);
        Assert.Equal(Etapa.Ingreso, Assert.Single(servicio.Etapas).Etapa);
        Assert.Equal(historial[1].Fecha, historial[2].Fecha);
    }

    [Fact]
    public async Task En_el_alta_solo_el_admin_puede_abrir_el_primer_servicio()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var delCliente = await http.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(empresa.Id).Con("loQueBuscaCliente", LoQueBusca), Http.Json);
        Assert.Equal(HttpStatusCode.BadRequest, delCliente.StatusCode);
        Assert.Contains("lo registra el técnico al confirmar", await delCliente.Content.ReadAsStringAsync());

        var delAdmin = await admin.PostAsJsonAsync("/api/equipos", Cuerpos.Equipo(empresa.Id).Con("loQueBuscaCliente", LoQueBusca), Http.Json);
        var conServicio = await delAdmin.LeerAsync<EquipoDto>();
        var sinServicio = await (await admin.PostAsJsonAsync("/api/equipos", Cuerpos.Equipo(empresa.Id), Http.Json)).LeerAsync<EquipoDto>();

        var historial = await (await admin.GetAsync($"/api/equipos/{conServicio.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Equal([TipoEvento.Alta, TipoEvento.Servicio], historial.Select(e => e.Tipo));
        Assert.Equal(LoQueBusca, historial[1].Servicio!.LoQueBuscaCliente);
        historial = await (await admin.GetAsync($"/api/equipos/{sinServicio.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Equal(TipoEvento.Alta, Assert.Single(historial).Tipo);
    }

    [Fact]
    public async Task El_historial_va_del_evento_mas_antiguo_al_mas_reciente_por_paginas()
    {
        var (_, equipo, admin) = await EquipoActivoAsync();
        var inicio = DateTimeOffset.UtcNow.AddDays(-30);
        for (var i = 0; i < 3; i++)
        {
            await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, inicio.AddDays(i * 5));
        }

        var primera = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial?pagina=1&tamano=2"))
            .LeerAsync<ListaPaginada<EventoHistorialDto>>();
        var segunda = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial?pagina=2&tamano=2"))
            .LeerAsync<ListaPaginada<EventoHistorialDto>>();
        var fueraDeRango = await admin.GetAsync($"/api/equipos/{equipo.Id}/historial?tamano=101");

        Assert.Equal(4, primera.Total);
        var todos = primera.Elementos.Concat(segunda.Elementos).ToList();
        Assert.Equal(4, todos.Count);
        Assert.Equal(todos.Select(e => e.Fecha).Order(), todos.Select(e => e.Fecha));
        // El alta del equipo de prueba es de hace minutos; los servicios, de días antes: el orden lo da la fecha.
        Assert.Equal([TipoEvento.Servicio, TipoEvento.Servicio, TipoEvento.Servicio, TipoEvento.Alta], todos.Select(e => e.Tipo));
        Assert.All(todos.Take(3), e => Assert.True(e.Servicio!.Entregado));
        Assert.Equal(HttpStatusCode.BadRequest, fueraDeRango.StatusCode);

        // La app pide lo más reciente primero: es el mismo orden al revés, también entre páginas.
        var recientes = new List<EventoHistorialDto>();
        foreach (var pagina in (int[])[1, 2])
        {
            recientes.AddRange((await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial?orden=reciente&pagina={pagina}&tamano=2"))
                .LeerAsync<ListaPaginada<EventoHistorialDto>>()).Elementos);
        }

        Assert.Equal(todos.Select(e => e.Id).Reverse(), recientes.Select(e => e.Id));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial?orden=otro")).StatusCode);

        // Confirmar abre el servicio en el mismo instante: lo último que pasó, el servicio, va primero.
        var pendiente = await api.Datos.CrearEquipoAsync(await api.Datos.CrearEmpresaAsync(), EstadoEquipo.Pendiente);
        await admin.PostAsJsonAsync($"/api/equipos/{pendiente.Id}/confirmacion", new { loQueBuscaCliente = "No enciende.", ficha = Cuerpos.Ficha() }, Http.Json);
        var simultaneos = await (await admin.GetAsync($"/api/equipos/{pendiente.Id}/historial?orden=reciente")).LeerAsync<ListaPaginada<EventoHistorialDto>>();
        Assert.Equal([TipoEvento.Servicio, TipoEvento.Confirmacion, TipoEvento.Alta], simultaneos.Elementos.Select(e => e.Tipo));
    }

    [Fact]
    public async Task La_ruta_eventos_de_la_fase_2_ya_no_existe()
    {
        var (_, equipo, admin) = await EquipoActivoAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/equipos/{equipo.Id}/eventos")).StatusCode);
    }
}
