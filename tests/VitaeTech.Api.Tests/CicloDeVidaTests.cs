using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Ciclo de vida de un equipo (RF-07 a RF-09): alta del cliente, revisión del admin (confirmar o rechazar) y baja.
/// Cada paso deja un evento y nada se borra (RNF-03).
/// </summary>
[Collection(ColeccionApi.Nombre)]
public sealed class CicloDeVidaTests(ApiFixture api)
{
    private const string MotivoValido = "El equipo se reemplazó por uno nuevo.";

    /// <summary>Criterio de salida de la Fase 2: un cliente registra un equipo y el admin lo confirma.</summary>
    [Fact]
    public async Task Cliente_da_de_alta_un_equipo_pendiente_y_el_admin_lo_confirma()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var httpCliente = await api.ClienteComoAsync(cliente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var alta = await httpCliente.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(empresa.Id), Http.Json);
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var equipo = await alta.LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.Pendiente, equipo.Estado);
        await using (var db = api.Datos.NuevoContexto())
        {
            Assert.Equal(cliente.Id, await db.Equipos.Where(e => e.Id == equipo.Id).Select(e => e.RegistradoPor).SingleAsync());
        }

        Assert.StartsWith("VT-", equipo.CodigoQr);

        var cola = await (await admin.GetAsync($"/api/equipos?estado=pendiente&empresaId={empresa.Id}")).LeerElementosAsync<EquipoDto>();
        Assert.Equal(equipo.Id, Assert.Single(cola).Id);
        Assert.All(cola, e => Assert.Equal(EstadoEquipo.Pendiente, e.Estado));

        // La ficha la completa el técnico al confirmar.
        Assert.Null(equipo.Ficha);
        var confirmacion = await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/confirmacion",
            Cuerpos.Confirmacion().Con("ficha", Cuerpos.Ficha()), Http.Json);
        var confirmado = await confirmacion.LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.Activo, confirmado.Estado);

        var eventos = await (await httpCliente.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Collection(eventos,
            e =>
            {
                Assert.Equal(TipoEvento.Alta, e.Tipo);
                Assert.Equal(Rol.Cliente, e.RolAutor);
                Assert.Equal(cliente.Id, e.AutorId);
                Assert.Equal(cliente.Nombre, e.AutorNombre);
                Assert.Equal(Cuerpos.EquipoDeCliente(empresa.Id)["queLePasa"], e.QueLePasa);
            },
            e =>
            {
                Assert.Equal(TipoEvento.Confirmacion, e.Tipo);
                Assert.Equal(Rol.Admin, e.RolAutor);
                Assert.Equal(api.Datos.Admin.Id, e.AutorId);
                // La versión anterior dice que no había ficha.
                Assert.Equal(JsonValueKind.Null, e.VersionAnterior!.Value.GetProperty("ficha").ValueKind);
            },
            e =>
            {
                // La confirmación abre el primer servicio con lo que busca el cliente (pendiente de la Fase 2).
                Assert.Equal(TipoEvento.Servicio, e.Tipo);
                Assert.Equal(Cuerpos.Confirmacion()["loQueBuscaCliente"], e.Servicio!.LoQueBuscaCliente);
                Assert.Equal(Etapa.Ingreso, e.Servicio.EtapaActual);
            });

        var visto = await (await httpCliente.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.Activo, visto.Estado);
    }

    /// <summary>El cliente no tiene por qué saber el procesador, la RAM ni dónde está el serial.</summary>
    [Fact]
    public async Task El_cliente_registra_sin_serial_ni_ficha_y_el_tecnico_los_completa_al_confirmar()
    {
        const string queLePasa = "No prende desde ayer y tiene la contabilidad adentro.";
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var equipo = await (await http.PostAsJsonAsync("/api/equipos",
            Cuerpos.EquipoDeCliente(empresa.Id).Con("serial", null).Con("queLePasa", queLePasa), Http.Json)).LeerAsync<EquipoDto>();
        Assert.Null(equipo.Serial);
        Assert.Null(equipo.Ficha);

        // Le llega al técnico como propuesta, también en la cola de revisión.
        var cola = await (await admin.GetAsync($"/api/equipos?estado=pendiente&empresaId={empresa.Id}")).LeerElementosAsync<EquipoDto>();
        Assert.Equal(queLePasa, Assert.Single(cola).QueLePasa);

        // Mientras falte algo no se confirma, y se dice qué.
        var ruta = $"/api/equipos/{equipo.Id}/confirmacion";
        var identificacion = new { tipo = "portatil", marca = "Lenovo", modelo = "ThinkPad T14", serial = "SN-HALLADO-01" };
        var sinNada = await admin.PostAsJsonAsync(ruta, Cuerpos.Confirmacion(), Http.Json);
        Assert.Equal(HttpStatusCode.BadRequest, sinNada.StatusCode);
        var errores = (await sinNada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errores.TryGetProperty("Ficha", out _));
        Assert.True(errores.TryGetProperty("Identificacion", out _));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync(ruta, Cuerpos.Confirmacion().Con("ficha", Cuerpos.Ficha()), Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync(ruta, Cuerpos.Confirmacion().Con("identificacion", identificacion), Http.Json)).StatusCode);

        var confirmado = await (await admin.PostAsJsonAsync(ruta,
            Cuerpos.Confirmacion().Con("identificacion", identificacion).Con("ficha", Cuerpos.Ficha()), Http.Json)).LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.Activo, confirmado.Estado);
        Assert.Equal("SN-HALLADO-01", confirmado.Serial);
        Assert.NotNull(confirmado.Ficha);
    }

    [Theory]
    [InlineData("queLePasa", null, "Cuenta qué le pasa al equipo.")]
    [InlineData("queLePasa", "Mal", "entre 5 y 4000 caracteres")]
    [InlineData("queLePasa", "No abre, la clave: gato123", "contraseñas")]
    [InlineData("ficha", "completa", "La ficha técnica la completa el técnico")]
    public async Task El_alta_del_cliente_exige_que_le_pasa_y_no_admite_la_ficha(string campo, string? valor, string mensaje)
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);

        var cuerpo = Cuerpos.EquipoDeCliente(empresa.Id).Con(campo, campo == "ficha" ? Cuerpos.Ficha() : valor);
        var respuesta = await http.PostAsJsonAsync("/api/equipos", cuerpo, Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains(mensaje, await respuesta.Content.ReadAsStringAsync());
    }

    /// <summary>Ni saltándose la API queda activo un equipo sin serial ni código interno.</summary>
    [Fact]
    public async Task La_base_de_datos_impide_activar_un_equipo_sin_identificador()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente, ajustar: e => e.Serial = null);
        await using var db = api.Datos.NuevoContexto();

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => db.Database.ExecuteSqlAsync($"UPDATE equipo SET estado = 'activo' WHERE id = {equipo.Id}"));
        Assert.Equal("ck_equipo_serial_o_codigo_interno", error.ConstraintName);
    }

    [Fact]
    public async Task Alta_en_una_empresa_ajena_o_inexistente_responde_404_y_no_crea_nada()
    {
        var propia = await api.Datos.CrearEmpresaAsync();
        var ajena = await api.Datos.CrearEmpresaAsync();
        var inactiva = await api.Datos.CrearEmpresaAsync(activa: false);
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, propia, inactiva);
        var http = await api.ClienteComoAsync(cliente);

        var enAjena = await http.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(ajena.Id), Http.Json);
        var enInexistente = await http.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(Guid.NewGuid()), Http.Json);
        var enInactiva = await http.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(inactiva.Id), Http.Json);

        // Misma respuesta en los tres casos: no se revela si la empresa existe.
        Assert.Equal(HttpStatusCode.NotFound, enAjena.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, enInexistente.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, enInactiva.StatusCode);

        await using var db = api.Datos.NuevoContexto();
        Assert.False(await db.Equipos.AnyAsync(e => e.EmpresaId == ajena.Id || e.EmpresaId == inactiva.Id));
    }

    [Fact]
    public async Task Cliente_no_ve_ni_toca_los_pendientes_de_otras_empresas()
    {
        var propia = await api.Datos.CrearEmpresaAsync();
        var ajena = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        var otroCliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, propia);
        await api.Datos.AsignarAsync(otroCliente, ajena);
        var pendienteAjeno = await api.Datos.CrearEquipoAsync(ajena, EstadoEquipo.Pendiente, otroCliente);
        var http = await api.ClienteComoAsync(cliente);

        var cola = await (await http.GetAsync("/api/equipos?estado=pendiente")).LeerElementosAsync<EquipoDto>();
        Assert.DoesNotContain(cola, e => e.Id == pendienteAjeno.Id);
        Assert.Empty(await (await http.GetAsync($"/api/equipos?empresaId={ajena.Id}")).LeerElementosAsync<EquipoDto>());

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/{pendienteAjeno.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/equipos/{pendienteAjeno.Id}/historial")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await http.PostAsJsonAsync($"/api/equipos/{pendienteAjeno.Id}/baja", new { motivo = MotivoValido }, Http.Json)).StatusCode);
        // Revisar es solo del admin, sea o no de su empresa.
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsync($"/api/equipos/{pendienteAjeno.Id}/confirmacion", null)).StatusCode);

        await using var db = api.Datos.NuevoContexto();
        Assert.Equal(EstadoEquipo.Pendiente, (await db.Equipos.SingleAsync(e => e.Id == pendienteAjeno.Id)).Estado);
    }

    [Fact]
    public async Task Confirmar_con_correcciones_guarda_la_version_anterior_en_el_evento()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var pendiente = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente, cliente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var cuerpo = new Dictionary<string, object?>(Cuerpos.Confirmacion())
        {
            ["identificacion"] = new { tipo = "escritorio", marca = "HP", modelo = "ProDesk 400 G9", serial = pendiente.Serial },
            ["ficha"] = Cuerpos.Ficha().Con("ramGb", 32),
        };
        var confirmado = await (await admin.PostAsJsonAsync($"/api/equipos/{pendiente.Id}/confirmacion", cuerpo, Http.Json))
            .LeerAsync<EquipoDto>();

        Assert.Equal(EstadoEquipo.Activo, confirmado.Estado);
        Assert.Equal(TipoEquipo.Escritorio, confirmado.Tipo);
        Assert.Equal("ProDesk 400 G9", confirmado.Modelo);
        Assert.Equal(32, confirmado.Ficha!.RamGb);

        var eventos = await (await admin.GetAsync($"/api/equipos/{pendiente.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        var anterior = Assert.Single(eventos, e => e.Tipo == TipoEvento.Confirmacion).VersionAnterior!.Value;
        var identificacion = anterior.GetProperty("identificacion");
        Assert.Equal("portatil", identificacion.GetProperty("tipo").GetString());
        Assert.Equal("Modelo de prueba", identificacion.GetProperty("modelo").GetString());
        Assert.Equal(8, anterior.GetProperty("ficha").GetProperty("ramGb").GetInt32());
    }

    /// <summary>RF-06: ningún equipo se activa sin ficha técnica completa.</summary>
    [Fact]
    public async Task Confirmar_un_equipo_sin_ficha_exige_enviar_la_ficha_completa()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var sinFicha = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente, conFicha: false);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ruta = $"/api/equipos/{sinFicha.Id}/confirmacion";

        var sinFichaEnElCuerpo = await admin.PostAsJsonAsync(ruta, Cuerpos.Confirmacion(), Http.Json);
        var soloIdentificacion = await admin.PostAsJsonAsync(ruta, Cuerpos.Confirmacion()
            .Con("identificacion", new { tipo = "portatil", marca = "Dell", modelo = "Latitude 5440", serial = sinFicha.Serial }), Http.Json);
        var fichaIncompleta = await admin.PostAsJsonAsync(ruta, Cuerpos.Confirmacion().Con("ficha", Cuerpos.Ficha().Con("procesador", null)), Http.Json);

        Assert.Equal(HttpStatusCode.BadRequest, sinFichaEnElCuerpo.StatusCode);
        Assert.Contains("El equipo no tiene ficha técnica", await sinFichaEnElCuerpo.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, soloIdentificacion.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, fichaIncompleta.StatusCode);

        // Nada cambió: sigue pendiente, sin ficha y sin evento de confirmación.
        var visto = await (await admin.GetAsync($"/api/equipos/{sinFicha.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.Pendiente, visto.Estado);
        Assert.Null(visto.Ficha);
        var eventos = await (await admin.GetAsync($"/api/equipos/{sinFicha.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Equal(TipoEvento.Alta, Assert.Single(eventos).Tipo);

        // Con la ficha completa en la misma confirmación, pasa a activo.
        var conFicha = await admin.PostAsJsonAsync(ruta, Cuerpos.Confirmacion().Con("ficha", Cuerpos.Ficha()), Http.Json);
        var confirmado = await conFicha.LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.Activo, confirmado.Estado);
        Assert.Equal("Intel Core i5-1235U", confirmado.Ficha!.Procesador);

        eventos = await (await admin.GetAsync($"/api/equipos/{sinFicha.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        var anterior = Assert.Single(eventos, e => e.Tipo == TipoEvento.Confirmacion).VersionAnterior!.Value;
        Assert.Equal(JsonValueKind.Null, anterior.GetProperty("ficha").ValueKind);
    }

    /// <summary>"Asignado a" es un dato personal: no entra en la versión anterior, que es inmutable (Ley 1581).</summary>
    [Fact]
    public async Task La_confirmacion_no_guarda_asignado_a_en_la_version_anterior()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var pendiente = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var confirmado = await admin.PostAsJsonAsync($"/api/equipos/{pendiente.Id}/confirmacion",
            Cuerpos.Confirmacion().Con("ficha", Cuerpos.Ficha().Con("asignadoA", "Gerencia (ficticia)")), Http.Json);

        Assert.Equal(HttpStatusCode.OK, confirmado.StatusCode);
        var historial = await (await admin.GetAsync($"/api/equipos/{pendiente.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        var anterior = historial.Single(e => e.Tipo == TipoEvento.Confirmacion).VersionAnterior!.Value;
        Assert.Equal(8, anterior.GetProperty("ficha").GetProperty("ramGb").GetInt32());
        Assert.False(anterior.GetProperty("ficha").TryGetProperty(DatosEquipo.ClaveAsignadoA, out _));
        Assert.DoesNotContain("Área de pruebas", anterior.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(JsonValueKind.Object, anterior.GetProperty("identificacion").ValueKind);
    }

    [Fact]
    public async Task Solo_se_revisa_un_equipo_pendiente()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var activo = await api.Datos.CrearEquipoAsync(empresa);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var confirmar = await admin.PostAsJsonAsync($"/api/equipos/{activo.Id}/confirmacion", Cuerpos.Confirmacion(), Http.Json);
        var rechazar = await admin.PostAsJsonAsync($"/api/equipos/{activo.Id}/rechazo", new { motivo = MotivoValido }, Http.Json);
        var inexistente = await admin.PostAsJsonAsync($"/api/equipos/{Guid.NewGuid()}/confirmacion", Cuerpos.Confirmacion(), Http.Json);

        Assert.Equal(HttpStatusCode.Conflict, confirmar.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rechazar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    /// <summary>
    /// Dos confirmaciones del mismo pendiente leen la misma versión (la barrera las retiene hasta que las dos llegan
    /// a guardar). Una gana; la otra recibe 409 "El equipo cambió" y no deja evento.
    /// </summary>
    [Fact]
    public async Task Dos_confirmaciones_a_la_vez_una_gana_y_la_otra_recibe_409()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var pendiente = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ruta = $"/api/equipos/{pendiente.Id}/confirmacion";

        api.Barrera.Armar(pendiente.Id, participantes: 2);
        var respuestas = await Task.WhenAll(
            admin.PostAsJsonAsync(ruta, Cuerpos.Confirmacion().Con("ficha", Cuerpos.Ficha().Con("ramGb", 16)), Http.Json),
            admin.PostAsJsonAsync(ruta, Cuerpos.Confirmacion().Con("ficha", Cuerpos.Ficha().Con("ramGb", 32)), Http.Json));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).Order());
        var perdedora = respuestas.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Contains("El equipo cambió", await perdedora.Content.ReadAsStringAsync());

        // Quedan los datos de la ganadora y un solo evento de confirmación.
        var ganadora = await respuestas.Single(r => r.StatusCode == HttpStatusCode.OK).LeerAsync<EquipoDto>();
        var visto = await (await admin.GetAsync($"/api/equipos/{pendiente.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.Activo, visto.Estado);
        Assert.Equal(ganadora.Ficha!.RamGb, visto.Ficha!.RamGb);
        var eventos = await (await admin.GetAsync($"/api/equipos/{pendiente.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Single(eventos, e => e.Tipo == TipoEvento.Confirmacion);
        Assert.Single(eventos, e => e.Tipo == TipoEvento.Servicio);
    }

    [Fact]
    public async Task Rechazo_exige_motivo_y_deja_el_equipo_rechazado_con_su_historial()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var pendiente = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente, cliente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ruta = $"/api/equipos/{pendiente.Id}/rechazo";

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(ruta, new { }, Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(ruta, new { motivo = "    " }, Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(ruta, new { motivo = "no" }, Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync(ruta, new { motivo = "Duplicado, clave: Secreta123" }, Http.Json)).StatusCode);

        var rechazado = await (await admin.PostAsJsonAsync(ruta, new { motivo = "Duplicado de otro equipo ya registrado." }, Http.Json))
            .LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.Rechazado, rechazado.Estado);

        // Un rechazado no se vuelve a revisar ni se da de baja.
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(ruta, new { motivo = MotivoValido }, Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync($"/api/equipos/{pendiente.Id}/confirmacion", Cuerpos.Confirmacion(), Http.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync($"/api/equipos/{pendiente.Id}/baja", new { motivo = MotivoValido }, Http.Json)).StatusCode);

        // El cliente ve el rechazo y su motivo.
        var http = await api.ClienteComoAsync(cliente);
        var eventos = await (await http.GetAsync($"/api/equipos/{pendiente.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Equal([TipoEvento.Alta, TipoEvento.Rechazo], eventos.Select(e => e.Tipo));
        Assert.Equal("Duplicado de otro equipo ya registrado.", eventos[1].Motivo);
        var visto = await (await http.GetAsync($"/api/equipos/{pendiente.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal("Duplicado de otro equipo ya registrado.", visto.MotivoRechazo);
    }

    [Fact]
    public async Task Baja_sin_motivo_responde_400_y_la_baja_no_borra_el_equipo_ni_sus_eventos()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var http = await api.ClienteComoAsync(cliente);
        var ruta = $"/api/equipos/{equipo.Id}/baja";

        var sinMotivo = await http.PostAsJsonAsync(ruta, new { }, Http.Json);
        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);
        Assert.Contains("Escribe el motivo.", await sinMotivo.Content.ReadAsStringAsync());
        // Sin cuerpo JSON la petición ni siquiera llega a validarse.
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await http.PostAsync(ruta, null)).StatusCode);
        Assert.Equal(EstadoEquipo.Activo, (await (await http.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>()).Estado);

        var deBaja = await (await http.PostAsJsonAsync(ruta, new { motivo = MotivoValido }, Http.Json)).LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.DeBaja, deBaja.Estado);
        Assert.Equal(HttpStatusCode.Conflict, (await http.PostAsJsonAsync(ruta, new { motivo = MotivoValido }, Http.Json)).StatusCode);

        // El equipo sigue ahí, con su ficha y su línea de vida completa.
        var visto = await (await http.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.DeBaja, visto.Estado);
        Assert.NotNull(visto.Ficha);
        var eventos = await (await http.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Equal([TipoEvento.Alta, TipoEvento.Baja], eventos.Select(e => e.Tipo));
        Assert.Equal(Rol.Cliente, eventos[1].RolAutor);
        Assert.Equal(MotivoValido, eventos[1].Motivo);

        await using var db = api.Datos.NuevoContexto();
        Assert.True(await db.Equipos.AnyAsync(e => e.Id == equipo.Id));
        Assert.True(await db.Fichas.AnyAsync(f => f.EquipoId == equipo.Id));
        Assert.Equal(2, await db.Eventos.CountAsync(e => e.EquipoId == equipo.Id));
    }

    [Fact]
    public async Task Con_un_servicio_abierto_solo_el_admin_da_de_baja_y_despues_lo_puede_terminar()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var servicio = await api.Datos.CrearServicioAsync(equipo, Etapa.Tratamiento, DateTimeOffset.UtcNow.AddHours(-5));
        var ruta = $"/api/equipos/{equipo.Id}/baja";

        var delCliente = await http.PostAsJsonAsync(ruta, new { motivo = MotivoValido }, Http.Json);
        Assert.Equal(HttpStatusCode.Conflict, delCliente.StatusCode);
        Assert.Contains("Habla con él", (await delCliente.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>(Http.Json))!.Detail);
        Assert.Equal(EstadoEquipo.Activo, (await (await http.GetAsync($"/api/equipos/{equipo.Id}")).LeerAsync<EquipoDto>()).Estado);

        var delAdmin = await (await admin.PostAsJsonAsync(ruta, new { motivo = MotivoValido }, Http.Json)).LeerAsync<EquipoDto>();
        Assert.Equal(EstadoEquipo.DeBaja, delAdmin.Estado);
        var entregado = await (await admin.PostAsJsonAsync($"/api/servicios/{servicio.Id}/etapas", new { entrega = new { } }, Http.Json))
            .LeerAsync<ServicioDto>();
        Assert.True(entregado.Entregado);

        // Con el servicio entregado, el cliente sí puede dar de baja.
        var otro = await api.Datos.CrearEquipoAsync(empresa);
        await api.Datos.CrearServicioAsync(otro, Etapa.Entrega, DateTimeOffset.UtcNow.AddHours(-5));
        Assert.Equal(HttpStatusCode.OK, (await http.PostAsJsonAsync($"/api/equipos/{otro.Id}/baja", new { motivo = MotivoValido }, Http.Json)).StatusCode);
    }

    [Fact]
    public async Task El_admin_da_de_baja_un_equipo_pendiente_de_cualquier_empresa()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var pendiente = await api.Datos.CrearEquipoAsync(empresa, EstadoEquipo.Pendiente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);

        var deBaja = await (await admin.PostAsJsonAsync($"/api/equipos/{pendiente.Id}/baja", new { motivo = MotivoValido }, Http.Json))
            .LeerAsync<EquipoDto>();

        Assert.Equal(EstadoEquipo.DeBaja, deBaja.Estado);
        var eventos = await (await admin.GetAsync($"/api/equipos/{pendiente.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        Assert.Equal(Rol.Admin, Assert.Single(eventos, e => e.Tipo == TipoEvento.Baja).RolAutor);
    }

    [Fact]
    public async Task La_api_no_ofrece_ninguna_forma_de_borrar_un_equipo()
    {
        var documento = await (await api.ClienteAnonimo().GetAsync("/swagger/v1/swagger.json")).LeerAsync<JsonElement>();
        var operacionesDelete = documento.GetProperty("paths").EnumerateObject()
            .Where(ruta => ruta.Name.StartsWith("/api/equipos", StringComparison.Ordinal))
            .Where(ruta => ruta.Value.TryGetProperty("delete", out _))
            .Select(ruta => ruta.Name);
        Assert.Empty(operacionesDelete);

        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await admin.DeleteAsync($"/api/equipos/{equipo.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/equipos/{equipo.Id}")).StatusCode);
    }

    /// <summary>RNF-03 también en la base: ni saltándose la API se borra un equipo o se reescribe un evento.</summary>
    [Fact]
    public async Task La_base_de_datos_impide_borrar_equipos_y_fichas_y_reescribir_eventos()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var equipo = await api.Datos.CrearEquipoAsync(empresa);
        await using var db = api.Datos.NuevoContexto();

        var intentos = new Func<Task>[]
        {
            () => db.Database.ExecuteSqlAsync($"DELETE FROM evento WHERE equipo_id = {equipo.Id}"),
            () => db.Database.ExecuteSqlAsync($"UPDATE evento SET fecha = now() WHERE equipo_id = {equipo.Id}"),
            () => db.Database.ExecuteSqlAsync($"DELETE FROM ficha_tecnica WHERE equipo_id = {equipo.Id}"),
            () => db.Database.ExecuteSqlAsync($"DELETE FROM equipo WHERE id = {equipo.Id}"),
        };

        foreach (var intento in intentos)
        {
            var error = await Assert.ThrowsAsync<PostgresException>(intento);
            // restrict_violation viene del trigger, no de una llave foránea (esa sería 23503).
            Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
        }

        Assert.Equal(1, await db.Eventos.CountAsync(e => e.EquipoId == equipo.Id));
        Assert.True(await db.Equipos.AnyAsync(e => e.Id == equipo.Id));
    }

    [Fact]
    public async Task Los_eventos_siguen_firmados_por_su_autor_aunque_este_desactivado()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);
        var equipo = await (await http.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(empresa.Id), Http.Json)).LeerAsync<EquipoDto>();

        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/usuarios/{cliente.Id}")).StatusCode);

        var eventos = await (await admin.GetAsync($"/api/equipos/{equipo.Id}/historial")).LeerElementosAsync<EventoHistorialDto>();
        var alta = Assert.Single(eventos);
        Assert.Equal(cliente.Id, alta.AutorId);
        Assert.Equal(cliente.Nombre, alta.AutorNombre);
    }

    [Fact]
    public async Task El_cliente_no_asigna_el_codigo_vt_y_el_admin_si()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var codigo = $"VT-{Guid.NewGuid():N}"[..11].ToUpperInvariant();

        var delCliente = await http.PostAsJsonAsync("/api/equipos", Cuerpos.EquipoDeCliente(empresa.Id).Con("codigoQr", codigo), Http.Json);
        Assert.Equal(HttpStatusCode.BadRequest, delCliente.StatusCode);
        Assert.Contains("El código VT lo asigna el técnico", await delCliente.Content.ReadAsStringAsync());

        var delAdmin = await (await admin.PostAsJsonAsync("/api/equipos", Cuerpos.Equipo(empresa.Id).Con("codigoQr", codigo), Http.Json))
            .LeerAsync<EquipoDto>();
        Assert.Equal(codigo, delAdmin.CodigoQr);
        Assert.Equal(EstadoEquipo.Activo, delAdmin.Estado);
    }
}
