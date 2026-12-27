using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Empresas;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;
using VitaeTech.Api.Usuarios;

namespace VitaeTech.Api.Tests;

/// <summary>
/// Editar desde una pantalla vieja: quien guarda sobre algo que otra persona ya cambió recibe 409 y no cambia nada. Aquí la
/// versión se escribe a mano en cada petición, así que <see cref="VersionAlDia"/> no interviene.
/// </summary>
[Collection(ColeccionApi.Nombre)]
public class PantallaViejaTests(ApiFixture api)
{
    private const string Motivo = "Motivo de prueba suficientemente largo.";

    /// <summary>Las acciones sobre un equipo que exigen la versión que se estaba viendo.</summary>
    public static TheoryData<string> AccionesDeEquipo =>
        ["confirmacion", "rechazo", "baja", "corregir equipo", "corregir etapa", "corregir cambio", "foto", "tratamiento", "servicio con tratamiento",
            "traslado"];

    private static string Json(object valor) => JsonSerializer.Serialize(valor, Http.Json);

    private async Task<EquipoDto> LeerAsync(HttpClient http, Guid id) => await (await http.GetAsync($"/api/equipos/{id}")).LeerAsync<EquipoDto>();

    /// <summary>Todo lo que se ve del equipo, para comprobar que nada cambió.</summary>
    private async Task<string> EstadoAsync(HttpClient http, Guid id) =>
        Json(await LeerAsync(http, id)) + await (await http.GetAsync($"/api/equipos/{id}/historial?tamano=100")).Content.ReadAsStringAsync();

    /// <summary>Un equipo listo para la acción, y cómo pedirla con la versión que se le dé.</summary>
    private async Task<(Guid EquipoId, HttpClient Admin, Func<uint?, Task<HttpResponseMessage>> Pedir)> PrepararAsync(string accion)
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var pendiente = accion is "confirmacion" or "rechazo";
        var equipo = await api.Datos.CrearEquipoAsync(await api.Datos.CrearEmpresaAsync(), pendiente ? EstadoEquipo.Pendiente : EstadoEquipo.Activo);
        var historial = accion == "corregir cambio" ? await api.Datos.CrearHistorialCompletoAsync(equipo) : null;
        var servicio = accion switch
        {
            "corregir etapa" => await api.Datos.CrearServicioAsync(equipo, Etapa.Diagnostico, DateTimeOffset.UtcNow.AddDays(-1)),
            "tratamiento" => await api.Datos.CrearServicioAsync(equipo, Etapa.Diagnostico, DateTimeOffset.UtcNow.AddDays(-1)),
            _ => null,
        };
        var destino = accion == "traslado" ? await api.Datos.CrearEmpresaAsync() : null;
        var ficha = Cuerpos.Ficha();
        object Tratamiento(uint? version) => new
        {
            loQueSeHizo = "Se cambió la memoria (prueba)",
            motivo = "Faltaba memoria (prueba)",
            cambios = new[] { new { clase = "hardware", componente = "Memoria RAM", despues = "16 GB", campoFicha = "ram_gb", valorFicha = "16" } },
            versionEquipo = version,
        };

        Task<HttpResponseMessage> PostAsync(string ruta, object cuerpo) => admin.PostAsJsonAsync(ruta, cuerpo, Http.Json);
        var deEquipo = $"/api/equipos/{equipo.Id}";
        return (equipo.Id, admin, version => accion switch
        {
            "confirmacion" => PostAsync($"{deEquipo}/confirmacion", new { loQueBuscaCliente = Motivo, ficha, versionEquipo = version }),
            "rechazo" => PostAsync($"{deEquipo}/rechazo", new { motivo = Motivo, versionEquipo = version }),
            "baja" => PostAsync($"{deEquipo}/baja", new { motivo = Motivo, versionEquipo = version }),
            "corregir equipo" => PostAsync($"{deEquipo}/correcciones", new { motivo = Motivo, equipo = new { ficha }, versionEquipo = version }),
            "corregir etapa" => PostAsync($"{deEquipo}/correcciones", new
            {
                motivo = Motivo,
                etapa = new { servicioId = servicio!.Id, etapa = "diagnostico", diagnostico = "Diagnóstico corregido", solucionPropuesta = "Otra solución" },
                versionEquipo = version,
            }),
            "corregir cambio" => PostAsync($"{deEquipo}/correcciones", new
            {
                motivo = Motivo,
                cambio = new { cambioId = historial!.Cambio.Id, componente = "Otro componente", antes = "Uno", despues = "Otro" },
                versionEquipo = version,
            }),
            "traslado" => PostAsync($"{deEquipo}/traslados", new { empresaId = destino!.Id, motivo = Motivo, diagnostico = Motivo, ficha, versionEquipo = version }),
            "foto" => admin.PostAsync($"{deEquipo}/foto", FotoCon(version)),
            "tratamiento" => PostAsync($"/api/servicios/{servicio!.Id}/etapas", new { tratamiento = Tratamiento(version) }),
            "servicio con tratamiento" => PostAsync($"{deEquipo}/servicios", new
            {
                loQueBuscaCliente = Motivo,
                diagnostico = new { diagnostico = "Falta memoria (prueba)", solucionPropuesta = "Ampliarla (prueba)" },
                tratamiento = Tratamiento(version),
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(accion), accion, null),
        });
    }

    private static MultipartFormDataContent FotoCon(uint? version)
    {
        var formulario = AdjuntosTests.Foto();
        // Vacía si falta: así llega un campo de formulario sin valor.
        formulario.Add(new StringContent(version?.ToString() ?? string.Empty), "versionEquipo");
        return formulario;
    }

    /// <summary>El 409 que reconoce la app.</summary>
    private static async Task AssertDesactualizadaAsync(HttpResponseMessage respuesta)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.StatusCode == HttpStatusCode.Conflict, $"Se esperaba 409 y llegó {(int)respuesta.StatusCode}: {cuerpo}");
        Assert.Equal("version_desactualizada", JsonDocument.Parse(cuerpo).RootElement.GetProperty("codigo").GetString());
    }

    [Theory]
    [MemberData(nameof(AccionesDeEquipo))]
    public async Task Con_la_version_vieja_responde_409_y_no_cambia_nada_y_con_la_vigente_si_guarda(string accion)
    {
        var (id, admin, pedir) = await PrepararAsync(accion);
        var alAbrir = await LeerAsync(admin, id);

        // Otra persona cambia el equipo mientras el formulario sigue abierto.
        await using (var db = api.Datos.NuevoContexto())
        {
            await db.Equipos.Where(e => e.Id == id).ExecuteUpdateAsync(s => s.SetProperty(e => e.Modelo, "Modelo nuevo"),
                TestContext.Current.CancellationToken);
        }

        var antes = await EstadoAsync(admin, id);
        await AssertDesactualizadaAsync(await pedir(alAbrir.Version));
        Assert.Equal(antes, await EstadoAsync(admin, id));

        var vigente = await LeerAsync(admin, id);
        Assert.NotEqual(alAbrir.Version, vigente.Version);
        var guardada = await pedir(vigente.Version);
        Assert.True(guardada.IsSuccessStatusCode, await guardada.Content.ReadAsStringAsync());
    }

    [Theory]
    [MemberData(nameof(AccionesDeEquipo))]
    public async Task Sin_la_version_responde_400(string accion)
    {
        var (id, admin, pedir) = await PrepararAsync(accion);
        var antes = await EstadoAsync(admin, id);

        var respuesta = await pedir(null);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("versi", JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync()).RootElement.GetProperty("errors").EnumerateObject()
            .Single().Value[0].GetString());
        Assert.Equal(antes, await EstadoAsync(admin, id));
    }

    [Fact]
    public async Task Una_correccion_vieja_no_devuelve_los_datos_que_otra_persona_ya_corrigio()
    {
        var equipo = await api.Datos.CrearEquipoAsync(await api.Datos.CrearEmpresaAsync());
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var alAbrir = await LeerAsync(admin, equipo.Id);
        object Correccion(Dictionary<string, object?> ficha, uint version) => new { motivo = Motivo, equipo = new { ficha }, versionEquipo = version };
        var original = new Dictionary<string, object?>
        {
            ["procesador"] = alAbrir.Ficha!.Procesador,
            ["ramGb"] = alAbrir.Ficha.RamGb,
            ["almacenamientoTipo"] = "ssd",
            ["almacenamientoGb"] = alAbrir.Ficha.AlmacenamientoGb,
            ["sistemaOperativo"] = alAbrir.Ficha.SistemaOperativo,
            ["versionSo"] = alAbrir.Ficha.VersionSo,
            ["usoPrincipal"] = alAbrir.Ficha.UsoPrincipal,
            ["asignadoA"] = alAbrir.Ficha.AsignadoA,
        };

        // Uno corrige la RAM; el otro, con la ficha de antes en pantalla, solo quería corregir la versión del sistema.
        (await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/correcciones", Correccion(original.Con("ramGb", 32), alAbrir.Version), Http.Json))
            .EnsureSuccessStatusCode();
        await AssertDesactualizadaAsync(await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/correcciones",
            Correccion(original.Con("versionSo", "2.0"), alAbrir.Version), Http.Json));

        Assert.Equal(32, (await LeerAsync(admin, equipo.Id)).Ficha!.RamGb);
    }

    [Fact]
    public async Task Abrir_un_servicio_y_cada_etapa_cambian_la_version_del_equipo()
    {
        var equipo = await api.Datos.CrearEquipoAsync(await api.Datos.CrearEmpresaAsync());
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var versiones = new List<uint> { (await LeerAsync(admin, equipo.Id)).Version };
        async Task<ServicioDto> RegistrarAsync(string ruta, object cuerpo)
        {
            var servicio = await (await admin.PostAsJsonAsync(ruta, cuerpo, Http.Json)).LeerAsync<ServicioDto>();
            versiones.Add((await LeerAsync(admin, equipo.Id)).Version);
            return servicio;
        }

        var servicio = await RegistrarAsync($"/api/equipos/{equipo.Id}/servicios", new { loQueBuscaCliente = Motivo });
        var etapas = $"/api/servicios/{servicio.Id}/etapas";
        await RegistrarAsync(etapas, new { diagnostico = new { diagnostico = "Falta memoria (prueba)", solucionPropuesta = "Ampliarla (prueba)" } });
        var antesDelTratamiento = versiones[^1];
        await RegistrarAsync(etapas, new { tratamiento = new { loQueSeHizo = "Se limpió (prueba)", motivo = "Tenía polvo (prueba)", versionEquipo = antesDelTratamiento } });

        // Quien tenía la ficha abierta desde antes del tratamiento no la puede pisar.
        await AssertDesactualizadaAsync(await admin.PostAsJsonAsync($"/api/equipos/{equipo.Id}/correcciones",
            new { motivo = Motivo, equipo = new { ficha = Cuerpos.Ficha() }, versionEquipo = antesDelTratamiento }, Http.Json));

        await RegistrarAsync(etapas, new { entrega = new { } });
        Assert.Equal(5, versiones.Distinct().Count());
    }

    [Fact]
    public async Task Editar_una_empresa_con_la_version_vieja_responde_409_y_sin_version_400()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ruta = $"/api/empresas/{empresa.Id}";
        async Task<EmpresaDto> EmpresaAsync() => await (await admin.GetAsync(ruta)).LeerAsync<EmpresaDto>();
        Task<HttpResponseMessage> GuardarAsync(string nombre, uint? version) =>
            admin.PutAsJsonAsync(ruta, new { nombre, tipo = "empresa", contacto = "contacto@prueba.example", activa = true, version }, Http.Json);
        var alAbrir = await EmpresaAsync();

        var primera = await (await GuardarAsync("Nombre nuevo", alAbrir.Version)).LeerAsync<EmpresaDto>();
        await AssertDesactualizadaAsync(await GuardarAsync("Nombre viejo", alAbrir.Version));
        Assert.Equal(HttpStatusCode.BadRequest, (await GuardarAsync("Nombre sin versión", null)).StatusCode);

        // Lo que devuelve el guardado sirve para seguir editando sin volver a leer.
        Assert.Equal(primera, await EmpresaAsync());
        Assert.Equal("Nombre nuevo", primera.Nombre);
        (await GuardarAsync("Otro nombre", primera.Version)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Editar_un_usuario_con_la_version_vieja_responde_409_y_sin_version_400()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var ruta = $"/api/usuarios/{usuario.Id}";
        async Task<UsuarioDto> UsuarioAsync() => await (await admin.GetAsync(ruta)).LeerAsync<UsuarioDto>();
        Task<HttpResponseMessage> GuardarAsync(string nombre, uint? version) =>
            admin.PutAsJsonAsync(ruta, new { nombre, correo = usuario.Correo, activo = true, version }, Http.Json);
        var alAbrir = await UsuarioAsync();

        var primera = await (await GuardarAsync("Nombre nuevo", alAbrir.Version)).LeerAsync<UsuarioDto>();
        await AssertDesactualizadaAsync(await GuardarAsync("Nombre viejo", alAbrir.Version));
        Assert.Equal(HttpStatusCode.BadRequest, (await GuardarAsync("Nombre sin versión", null)).StatusCode);

        Assert.Equal("Nombre nuevo", (await UsuarioAsync()).Nombre);
        (await GuardarAsync("Otro nombre", primera.Version)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Toda_ruta_que_escribe_dice_si_exige_la_version()
    {
        // Las que exigen la versión están probadas arriba; las demás, con su razón. Una ruta nueva obliga a decidir.
        string[] exigen =
        [
            "POST api/equipos/{id:guid}/confirmacion", "POST api/equipos/{id:guid}/rechazo", "POST api/equipos/{id:guid}/baja",
            "POST api/equipos/{equipoId:guid}/correcciones", "POST api/equipos/{id:guid}/foto", "POST api/equipos/{equipoId:guid}/traslados",
            "POST api/servicios/{id:guid}/etapas", "POST api/equipos/{equipoId:guid}/servicios", // Solo si traen un tratamiento.
            "PUT api/empresas/{id:guid}", "PUT api/usuarios/{id:guid}",
            "POST api/eventos/{eventoId:guid}/interno", // Con su propia versión: ParteInternaTests.
        ];
        string[] noLaNecesitan =
        [
            "POST api/auth/login", "POST api/auth/refresh", "POST api/auth/logout", "POST api/invitaciones/aceptar", // No editan datos.
            "POST api/invitaciones/consulta", "POST api/privacidad/autorizacion", // La segunda lleva la versión del aviso: PrivacidadTests.
            "POST api/equipos", "POST api/empresas", "POST api/usuarios", "POST api/servicios/{id:guid}/evidencias", // Solo agregan.
            "POST api/usuarios/{id:guid}/invitacion", // Anula los enlaces anteriores a propósito.
            "DELETE api/empresas/{id:guid}", "DELETE api/usuarios/{id:guid}", // Desactivar dos veces da lo mismo.
            "POST api/supresiones", "POST api/supresiones/{id:guid}/buscar", "POST api/supresiones/{id:guid}/cierre", // Agregan, leen o cierran.
            "PUT api/supresiones/{id:guid}/motivo", // Solo con la solicitud abierta, y no guarda nada anterior a propósito.
            // Borran lo que se confirmó. Tachar responde 409 si un texto cambió desde la búsqueda: SupresionesTests.
            "POST api/supresiones/{id:guid}/tachar", "POST api/supresiones/{id:guid}/archivos/{archivoId:guid}/borrar",
            "POST api/supresiones/{id:guid}/cuenta",
            "PUT api/usuarios/{usuarioId:guid}/membresias/{empresaId:guid}", "DELETE api/usuarios/{usuarioId:guid}/membresias/{empresaId:guid}",
        ];

        var escriben = api.Fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .SelectMany(e => (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"]).Where(m => m != "GET")
                .Select(m => $"{m} {e.RoutePattern.RawText!.TrimStart('/')}"));

        Assert.Equal(exigen.Concat(noLaNecesitan).Order(), escriben.Distinct().Order());
    }
}
