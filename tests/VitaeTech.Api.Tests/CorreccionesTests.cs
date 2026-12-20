using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Correcciones (RF-13): lo corregido no cambia, la corrección guarda la versión anterior y la nueva, el historial muestra
/// la vigente, y "asignado a" nunca entra en las versiones (Ley 1581).
/// </summary>
[Collection(ColeccionApi.Nombre)]
public class CorreccionesTests(ApiFixture api)
{
    private const string Motivo = "El texto tenía un error de digitación.";

    private static Dictionary<string, object?> CorreccionDiagnostico(Guid servicioId, string diagnostico) => new()
    {
        ["motivo"] = Motivo,
        ["etapa"] = new
        {
            servicioId,
            etapa = "diagnostico",
            diagnostico,
            solucionPropuesta = "Solución de prueba",
        },
    };

    /// <summary>La ficha del equipo de prueba tal como la crea <see cref="DatosDePrueba.CrearEquipoAsync"/>.</summary>
    private static Dictionary<string, object?> FichaDePrueba() => new()
    {
        ["procesador"] = "Procesador de prueba",
        ["ramGb"] = 8,
        ["almacenamientoTipo"] = "ssd",
        ["almacenamientoGb"] = 256,
        ["sistemaOperativo"] = "Sistema de prueba",
        ["versionSo"] = "1.0",
        ["usoPrincipal"] = "Pruebas",
        ["asignadoA"] = "Área de pruebas",
    };

    /// <summary>Compara por contenido: PostgreSQL guarda jsonb con las claves en su propio orden.</summary>
    private static void AssertJson(string esperado, JsonElement real) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(esperado), JsonNode.Parse(real.GetRawText())),
            $"Se esperaba {esperado} y llegó {real.GetRawText()}");

    private async Task<(Equipo Equipo, EventoServicio Servicio, HttpClient Admin)> EquipoConServicioAsync(Etapa hasta = Etapa.Tratamiento)
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var servicio = await api.Datos.CrearServicioAsync(equipo, hasta, DateTimeOffset.UtcNow.AddDays(-2));
        return (equipo, servicio, await api.ClienteComoAsync(api.Datos.Admin));
    }

    [Fact]
    public async Task Corregir_un_diagnostico_conserva_el_original_y_el_historial_muestra_la_version_vigente()
    {
        var (equipo, servicio, admin) = await EquipoConServicioAsync();
        var ruta = $"/api/equipos/{equipo.Id}/correcciones";

        var primera = await admin.PostAsJsonAsync(ruta, CorreccionDiagnostico(servicio.Id, "Memoria RAM de 8 GB insuficiente."), Http.Json);
        Assert.Equal(HttpStatusCode.Created, primera.StatusCode);
        var evento = await primera.LeerAsync<EventoHistorialDto>();
        Assert.Equal(TipoEvento.Correccion, evento.Tipo);
        var correccion = evento.Correccion!;
        Assert.Equal(ObjetivoCorreccion.Evento, correccion.Objetivo);
        Assert.Equal(servicio.Id, correccion.EventoCorregidoId);
        Assert.Equal(Motivo, correccion.Motivo);
        // Solo el campo que cambió: la solución propuesta llegó igual y no entra en las versiones.
        AssertJson("""{"etapa":"diagnostico","diagnostico":"Diagnóstico de prueba"}""", correccion.VersionAnterior);
        AssertJson("""{"etapa":"diagnostico","diagnostico":"Memoria RAM de 8 GB insuficiente."}""", correccion.VersionNueva);

        var visto = await (await admin.GetAsync($"/api/servicios/{servicio.Id}")).LeerAsync<ServicioDto>();
        var diagnostico = visto.Etapas.Single(e => e.Etapa == Etapa.Diagnostico);
        Assert.Equal("Memoria RAM de 8 GB insuficiente.", diagnostico.Diagnostico);
        Assert.True(diagnostico.Corregida);
        Assert.All(visto.Etapas.Where(e => e.Etapa != Etapa.Diagnostico), e => Assert.False(e.Corregida));

        // La fila original no cambió.
        await using (var db = api.Datos.NuevoContexto())
        {
            var original = await db.EtapasServicio.IgnoreQueryFilters()
                .SingleAsync(e => e.ServicioId == servicio.Id && e.Etapa == Etapa.Diagnostico);
            Assert.Equal("Diagnóstico de prueba", original.Diagnostico);
        }

        // Una segunda corrección parte de la versión vigente, y las dos quedan.
        var segunda = await admin.PostAsJsonAsync(ruta, CorreccionDiagnostico(servicio.Id, "Memoria RAM de 8 GB, insuficiente para el uso."), Http.Json);
        var anterior = (await segunda.LeerAsync<EventoHistorialDto>()).Correccion!.VersionAnterior;
        Assert.Equal("Memoria RAM de 8 GB insuficiente.", anterior.GetProperty("diagnostico").GetString());
        var historial = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Equal(2, historial.Count(e => e.Tipo == TipoEvento.Correccion));
        var servicioEnHistorial = historial.Single(e => e.Tipo == TipoEvento.Servicio).Servicio!;
        Assert.Equal("Memoria RAM de 8 GB, insuficiente para el uso.",
            servicioEnHistorial.Etapas.Single(e => e.Etapa == Etapa.Diagnostico).Diagnostico);
    }

    [Fact]
    public async Task Corregir_el_ingreso_cambia_lo_que_busca_el_cliente_y_puede_vaciar_la_observacion()
    {
        var (equipo, servicio, admin) = await EquipoConServicioAsync(Etapa.Ingreso);
        var ruta = $"/api/equipos/{equipo.Id}/correcciones";

        var conObservacion = await admin.PostAsJsonAsync(ruta, new
        {
            motivo = Motivo,
            etapa = new { servicioId = servicio.Id, etapa = "ingreso", loQueBuscaCliente = "Revisar por qué se apaga solo.", observacion = "Llegó sin cargador." },
        }, Http.Json);
        var sinObservacion = await admin.PostAsJsonAsync(ruta, new
        {
            motivo = "La observación era de otro equipo.",
            etapa = new { servicioId = servicio.Id, etapa = "ingreso", loQueBuscaCliente = "Revisar por qué se apaga solo." },
        }, Http.Json);

        Assert.Equal(HttpStatusCode.Created, conObservacion.StatusCode);
        var vaciada = (await sinObservacion.LeerAsync<EventoHistorialDto>()).Correccion!;
        AssertJson("""{"etapa":"ingreso","observacion":null}""", vaciada.VersionNueva);
        var visto = await (await admin.GetAsync($"/api/servicios/{servicio.Id}")).LeerAsync<ServicioDto>();
        Assert.Equal("Revisar por qué se apaga solo.", visto.LoQueBuscaCliente);
        Assert.Null(visto.Etapas[0].Observacion);
        Assert.True(visto.Etapas[0].Corregida);
    }

    private static object FechaDiagnostico(Guid servicioId, DateTimeOffset fecha) => new
    {
        motivo = "El servicio se registró días después y la fecha quedó mal.",
        etapa = new
        {
            servicioId,
            etapa = "diagnostico",
            diagnostico = "Diagnóstico de prueba",
            solucionPropuesta = "Solución de prueba",
            fecha,
        },
    };

    [Fact]
    public async Task Corregir_la_fecha_de_una_etapa_conserva_la_anterior_y_reordena_la_linea_de_vida()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var inicioA = DateTimeOffset.UtcNow.AddDays(-10);
        var inicioB = DateTimeOffset.UtcNow.AddDays(-5);
        var servicioA = await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, inicioA);
        var servicioB = await api.Datos.CrearServicioAsync(equipo, Etapa.Entrega, inicioB);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ruta = $"/api/equipos/{equipo.Id}/correcciones";

        // El diagnóstico de B fue media hora después del ingreso, no una hora.
        var respuesta = await admin.PostAsJsonAsync(ruta, FechaDiagnostico(servicioB.Id, inicioB.AddMinutes(30)), Http.Json);
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var correccion = (await respuesta.LeerAsync<EventoHistorialDto>()).Correccion!;
        Assert.Equal(["etapa", "fecha"], correccion.VersionAnterior.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal(inicioB.AddHours(1), correccion.VersionAnterior.GetProperty("fecha").GetDateTimeOffset(), TimeSpan.FromMilliseconds(1));
        Assert.Equal(inicioB.AddMinutes(30), correccion.VersionNueva.GetProperty("fecha").GetDateTimeOffset(), TimeSpan.FromMilliseconds(1));
        var visto = await (await admin.GetAsync($"/api/servicios/{servicioB.Id}")).LeerAsync<ServicioDto>();
        var diagnostico = visto.Etapas.Single(e => e.Etapa == Etapa.Diagnostico);
        Assert.Equal(inicioB.AddMinutes(30), diagnostico.Fecha, TimeSpan.FromMilliseconds(1));
        Assert.True(diagnostico.Corregida);

        // B ingresó en realidad antes que A: la línea de vida se ordena por la fecha corregida.
        var ingreso = await admin.PostAsJsonAsync(ruta, new
        {
            motivo = "El equipo ingresó antes; se anotó con la fecha del día del registro.",
            etapa = new { servicioId = servicioB.Id, etapa = "ingreso", loQueBuscaCliente = "Lo que busca el cliente (prueba)", fecha = inicioA.AddDays(-2) },
        }, Http.Json);
        Assert.Equal(HttpStatusCode.Created, ingreso.StatusCode);
        var historial = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        var servicios = historial.Where(e => e.Tipo == TipoEvento.Servicio).ToList();
        Assert.Equal([servicioB.Id, servicioA.Id], servicios.Select(e => e.Id));
        Assert.Equal(inicioA.AddDays(-2), servicios[0].Fecha, TimeSpan.FromMilliseconds(1));
        Assert.Equal(inicioA.AddDays(-2), servicios[0].Servicio!.Fecha, TimeSpan.FromMilliseconds(1));
        Assert.Equal(historial.Select(e => e.Fecha).Order(), historial.Select(e => e.Fecha));

        // El registro original no cambió.
        await using var db = api.Datos.NuevoContexto();
        var original = await db.EtapasServicio.IgnoreQueryFilters().SingleAsync(e => e.ServicioId == servicioB.Id && e.Etapa == Etapa.Diagnostico);
        Assert.Equal(inicioB.AddHours(1), original.Fecha, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Una_fecha_que_romperia_el_orden_de_las_etapas_o_futura_responde_400()
    {
        var (equipo, servicio, admin) = await EquipoConServicioAsync();
        var inicio = (await (await admin.GetAsync($"/api/servicios/{servicio.Id}")).LeerAsync<ServicioDto>()).Etapas[0].Fecha;
        var ruta = $"/api/equipos/{equipo.Id}/correcciones";

        var antesDelIngreso = await admin.PostAsJsonAsync(ruta, FechaDiagnostico(servicio.Id, inicio.AddMinutes(-1)), Http.Json);
        var despuesDelTratamiento = await admin.PostAsJsonAsync(ruta, FechaDiagnostico(servicio.Id, inicio.AddHours(3)), Http.Json);
        var futura = await admin.PostAsJsonAsync(ruta, FechaDiagnostico(servicio.Id, DateTimeOffset.UtcNow.AddDays(1)), Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, antesDelIngreso.StatusCode);
        Assert.Contains("no retroceden", await antesDelIngreso.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, despuesDelTratamiento.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, futura.StatusCode);
        var visto = await (await admin.GetAsync($"/api/servicios/{servicio.Id}")).LeerAsync<ServicioDto>();
        Assert.All(visto.Etapas, e => Assert.False(e.Corregida));
        var historial = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.DoesNotContain(historial, e => e.Tipo == TipoEvento.Correccion);
    }

    [Fact]
    public async Task Corregir_un_cambio_de_componente_no_toca_la_ficha()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var historial = await api.Datos.CrearHistorialCompletoAsync(equipo);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/correcciones", new
        {
            motivo = Motivo,
            cambio = new { cambioId = historial.Cambio.Id, componente = "Memoria RAM DDR4", antes = "8 GB", despues = "16 GB (dos módulos)" },
        }, Http.Json);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var correccion = (await respuesta.LeerAsync<EventoHistorialDto>()).Correccion!;
        AssertJson("""{"componente":"Memoria RAM","despues":"16 GB"}""", correccion.VersionAnterior);
        var eventos = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        var cambio = eventos.Single(e => e.Tipo == TipoEvento.CambioComponente).Cambio!;
        Assert.Equal(("Memoria RAM DDR4", "16 GB (dos módulos)", true), (cambio.Componente, cambio.Despues, cambio.Corregido));
        var enServicio = eventos.Single(e => e.Tipo == TipoEvento.Servicio).Servicio!.Cambios.Single();
        Assert.Equal("Memoria RAM DDR4", enServicio.Componente);
        var visto = await (await admin.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal(8, visto.Ficha!.RamGb);
    }

    [Fact]
    public async Task Corregir_el_equipo_guarda_solo_lo_que_cambia_y_asignado_a_queda_aparte()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/correcciones", new
        {
            motivo = "Se registró mal el modelo y la RAM.",
            equipo = new
            {
                identificacion = new { tipo = "portatil", marca = "Marca de prueba", modelo = "Modelo corregido", serial = equipo.Serial },
                ficha = FichaDePrueba().Con("ramGb", 16).Con("asignadoA", "Contabilidad (ficticia)"),
            },
        }, Http.Json);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var correccion = (await respuesta.LeerAsync<EventoHistorialDto>()).Correccion!;
        Assert.Equal(ObjetivoCorreccion.Equipo, correccion.Objetivo);
        Assert.Null(correccion.EventoCorregidoId);
        AssertJson("""{"identificacion":{"modelo":"Modelo de prueba"},"ficha":{"ramGb":8}}""", correccion.VersionAnterior);
        AssertJson("""{"identificacion":{"modelo":"Modelo corregido"},"ficha":{"ramGb":16}}""", correccion.VersionNueva);
        var dato = Assert.Single(correccion.DatosPersonales);
        Assert.Equal(("asignado_a", "Área de pruebas", "Contabilidad (ficticia)"), (dato.Campo, dato.ValorAnterior, dato.ValorNuevo));

        var visto = await (await admin.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal(("Modelo corregido", 16, "Contabilidad (ficticia)"), (visto.Modelo, visto.Ficha!.RamGb, visto.Ficha.AsignadoA));

        // En la base, las versiones no tienen el dato personal; solo la tabla que la Fase 5 podrá anonimizar.
        await using var db = api.Datos.NuevoContexto();
        var guardada = await db.Correcciones.IgnoreQueryFilters().SingleAsync(c => c.Evento.EquipoId == equipo.Id);
        Assert.DoesNotContain("asignado", guardada.VersionAnterior + guardada.VersionNueva, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Área de pruebas", guardada.VersionAnterior + guardada.VersionNueva, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cambiar_solo_asignado_a_es_una_correccion_con_versiones_vacias()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var respuesta = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/correcciones",
            new { motivo = "El equipo pasó a otra área.", equipo = new { ficha = FichaDePrueba().Con("asignadoA", "Recepción") } }, Http.Json);

        var correccion = (await respuesta.LeerAsync<EventoHistorialDto>()).Correccion!;
        Assert.Equal("{}", correccion.VersionAnterior.GetRawText());
        Assert.Equal("{}", correccion.VersionNueva.GetRawText());
        Assert.Equal("Recepción", Assert.Single(correccion.DatosPersonales).ValorNuevo);
    }

    [Fact]
    public async Task Una_correccion_que_no_cambia_nada_o_mal_armada_responde_400()
    {
        var (equipo, servicio, admin) = await EquipoConServicioAsync();
        var ruta = $"/api/equipos/{equipo.Id}/correcciones";
        var etapa = new { servicioId = servicio.Id, etapa = "diagnostico", diagnostico = "Diagnóstico de prueba", solucionPropuesta = "Solución de prueba" };

        var igual = await admin.PostAsJsonAsync(ruta, new { motivo = Motivo, etapa }, Http.Json);
        var igualConEspacios = await admin.PostAsJsonAsync(ruta, new { motivo = Motivo, etapa = etapa with { diagnostico = "  Diagnóstico de prueba " } }, Http.Json);
        var sinMotivo = await admin.PostAsJsonAsync(ruta, new { etapa }, Http.Json);
        var conSecreto = await admin.PostAsJsonAsync(ruta, new { motivo = "Se anotó la contraseña: 1234 por error", etapa }, Http.Json);
        var nada = await admin.PostAsJsonAsync(ruta, new { motivo = Motivo }, Http.Json);
        var dos = await admin.PostAsJsonAsync(ruta, new { motivo = Motivo, etapa, equipo = new { ficha = FichaDePrueba() } }, Http.Json);
        var faltaCampo = await admin.PostAsJsonAsync(ruta,
            new { motivo = Motivo, etapa = new { servicioId = servicio.Id, etapa = "diagnostico", diagnostico = "Otro diagnóstico" } }, Http.Json);
        // Con un cambio de verdad, la misma corrección sí pasa.
        var distinta = await admin.PostAsJsonAsync(ruta, new { motivo = Motivo, etapa = etapa with { diagnostico = "Otro diagnóstico" } }, Http.Json);
        var deOtraEtapa = await admin.PostAsJsonAsync(ruta, new
        {
            motivo = Motivo,
            etapa = new { servicioId = servicio.Id, etapa = "diagnostico", diagnostico = "Otro diagnóstico", solucionPropuesta = "Otra solución", loQueSeHizo = "No va aquí" },
        }, Http.Json);
        var cambioVacio = await admin.PostAsJsonAsync(ruta, new { motivo = Motivo, cambio = new { cambioId = Guid.NewGuid(), componente = "Disco" } }, Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, igual.StatusCode);
        Assert.Contains("no cambia nada", await igual.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, igualConEspacios.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, conSecreto.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, nada.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, dos.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, faltaCampo.StatusCode);
        Assert.Equal(HttpStatusCode.Created, distinta.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, deOtraEtapa.StatusCode);
        Assert.Contains("no es de la etapa", await deOtraEtapa.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, cambioVacio.StatusCode);
    }

    [Fact]
    public async Task Lo_que_no_es_de_este_equipo_da_404_y_lo_que_no_se_puede_corregir_409()
    {
        var (equipo, servicio, admin) = await EquipoConServicioAsync(Etapa.Ingreso);
        var empresa = await api.Datos.CrearEmpresaAsync();
        var otro = await api.Datos.CrearEquipoAsync(empresa);
        var servicioAjeno = await api.Datos.CrearServicioAsync(otro, Etapa.Diagnostico, DateTimeOffset.UtcNow.AddDays(-1));
        var pendiente = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente);
        var ruta = $"/api/equipos/{equipo.Id}/correcciones";

        var sinDiagnostico = await admin.PostAsJsonAsync(ruta, CorreccionDiagnostico(servicio.Id, "Otro diagnóstico"), Http.Json);
        var deOtroEquipo = await admin.PostAsJsonAsync(ruta, CorreccionDiagnostico(servicioAjeno.Id, "Otro diagnóstico"), Http.Json);
        var noEsCambio = await admin.PostAsJsonAsync(ruta,
            new { motivo = Motivo, cambio = new { cambioId = servicio.Id, componente = "Disco", despues = "SSD" } }, Http.Json);
        var altaComoServicio = await admin.PostAsJsonAsync(ruta, CorreccionDiagnostico(equipo.Eventos.Single().Id, "Otro diagnóstico"), Http.Json);
        var enPendiente = await admin.PostAsJsonAsync($"/api/equipos/{pendiente.Id}/correcciones",
            new { motivo = Motivo, equipo = new { ficha = FichaDePrueba().Con("ramGb", 32) } }, Http.Json);
        var inexistente = await admin.PostAsJsonAsync($"/api/equipos/{Guid.NewGuid()}/correcciones",
            new { motivo = Motivo, equipo = new { ficha = FichaDePrueba() } }, Http.Json);

        Assert.Equal(HttpStatusCode.Conflict, sinDiagnostico.StatusCode);
        Assert.Contains("aún no tiene la etapa", await sinDiagnostico.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, deOtroEquipo.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noEsCambio.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, altaComoServicio.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, enPendiente.StatusCode);
        Assert.Contains("se corrige al confirmarlo", await enPendiente.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task El_cliente_no_corrige_pero_ve_el_motivo_y_la_version_anterior()
    {
        var (equipo, servicio, admin) = await EquipoConServicioAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await using (var db = api.Datos.NuevoContexto())
        {
            var empresaId = await db.Equipos.IgnoreQueryFilters().Where(e => e.Id == equipo.Id).Select(e => e.EmpresaId).SingleAsync();
            await api.Datos.AsignarAsync(cliente, await db.Empresas.IgnoreQueryFilters().SingleAsync(e => e.Id == empresaId));
        }

        var http = await api.ClienteComoAsync(cliente);
        var ruta = $"/api/equipos/{equipo.Id}/correcciones";

        var delCliente = await http.PostAsJsonAsync(ruta, CorreccionDiagnostico(servicio.Id, "Lo corrijo yo."), Http.Json);
        await admin.PostAsJsonAsync(ruta, CorreccionDiagnostico(servicio.Id, "Memoria RAM de 8 GB insuficiente."), Http.Json);

        Assert.Equal(HttpStatusCode.Forbidden, delCliente.StatusCode);
        var historial = await (await http.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        var correccion = historial.Single(e => e.Tipo == TipoEvento.Correccion).Correccion!;
        Assert.Equal(Motivo, correccion.Motivo);
        Assert.Equal("Diagnóstico de prueba", correccion.VersionAnterior.GetProperty("diagnostico").GetString());
    }

    /// <summary>Las dos leen la misma versión vigente; la barrera las retiene hasta guardar. Una gana y la otra recibe 409.</summary>
    [Fact]
    public async Task Dos_correcciones_del_mismo_equipo_a_la_vez_una_gana_y_la_otra_recibe_409()
    {
        var (equipo, servicio, admin) = await EquipoConServicioAsync();
        var ruta = $"/api/equipos/{equipo.Id}/correcciones";

        api.Barrera.Armar(equipo.Id, participantes: 2);
        var respuestas = await Task.WhenAll(
            admin.PostAsJsonAsync(ruta, CorreccionDiagnostico(servicio.Id, "Primera versión corregida."), Http.Json),
            admin.PostAsJsonAsync(ruta, CorreccionDiagnostico(servicio.Id, "Segunda versión corregida."), Http.Json));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).Order());
        Assert.Contains("El equipo cambió", await respuestas.Single(r => r.StatusCode == HttpStatusCode.Conflict).Content.ReadAsStringAsync());
        var historial = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Single(historial, e => e.Tipo == TipoEvento.Correccion);
    }
}
