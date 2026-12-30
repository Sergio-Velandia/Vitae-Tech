using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Informes;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>La demo por dentro (RF-22): el reinicio, la entrada sin contraseña, qué puede hacer un visitante y cuánto.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class DemoTests(ApiFixture api)
{
    [Fact]
    public async Task El_reinicio_vuelve_a_los_datos_de_ejemplo_y_saca_a_quien_estaba_dentro()
    {
        await using var demo = await ApiDemo.IniciarAsync(api);
        var (http, cookie) = await EntrarAsync(demo, "tecnico");
        var equipo = await RegistrarEquipoAsync(demo, http);
        var orden = await AbrirServicioAsync(http, equipo);
        var ciclo = demo.Estado.ReiniciadaEn;
        var antes = await HuellaAsync(demo);

        await demo.Reinicio.ReiniciarAsync(CancellationToken.None);

        Assert.NotEqual(antes, await HuellaAsync(demo));
        Assert.Equal((3L, 3L, 7L), (await ContarAsync(demo, "usuario"), await ContarAsync(demo, "empresa"), await ContarAsync(demo, "equipo")));
        Assert.Equal(0, await ApiDemo.LeerAsync<long>(demo.Cadena, "SELECT count(*) FROM equipo WHERE marca = 'Marca del visitante'"));
        Assert.True(demo.Estado.ReiniciadaEn > ciclo);
        // La sesión de antes ya no sirve, ni para pedir datos ni para renovarse: la app lo explica y ofrece volver a entrar.
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/equipos")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync(demo, cookie)).StatusCode);

        var (otra, _) = await EntrarAsync(demo, "tecnico");
        // El consecutivo de las órdenes también vuelve al inicio.
        Assert.Equal(orden, await AbrirServicioAsync(otra, await RegistrarEquipoAsync(demo, otra)));
    }

    [Fact]
    public async Task Si_el_reinicio_falla_a_la_mitad_todo_queda_como_estaba()
    {
        await using var demo = await ApiDemo.IniciarAsync(api);
        var (http, _) = await EntrarAsync(demo, "tecnico");
        await RegistrarEquipoAsync(demo, http);
        var antes = await HuellaAsync(demo);
        var ciclo = demo.Estado.ReiniciadaEn;
        // Falla al sembrar, cuando las tablas ya se vaciaron.
        await ApiDemo.EjecutarAsync(demo.Cadena, """
            CREATE FUNCTION falla() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'falla a propósito'; END $$;
            CREATE TRIGGER falla BEFORE INSERT ON equipo FOR EACH ROW EXECUTE FUNCTION falla();
            """);

        await Assert.ThrowsAnyAsync<Exception>(() => demo.Reinicio.ReiniciarAsync(CancellationToken.None));

        Assert.Equal(antes, await HuellaAsync(demo));
        Assert.Equal(ciclo, demo.Estado.ReiniciadaEn);
        // Quien estaba dentro sigue trabajando, con la misma sesión, y se puede seguir entrando.
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/equipos")).StatusCode);
        await EntrarAsync(demo, "cliente");
    }

    [Fact]
    public async Task Empieza_en_una_base_vacia_y_al_volver_a_arrancar_la_reconoce_por_la_marca_y_la_reinicia()
    {
        var cadena = await ApiDemo.NuevaBaseAsync(api, migrada: false);
        await using var demo = new ApiDemo(cadena, ApiDemo.CrearFabrica(cadena));
        _ = demo.Fabrica.Server;
        await RegistrarEquipoAsync(demo, (await EntrarAsync(demo, "tecnico")).Http);

        await using var otraVez = new ApiDemo(demo.Cadena, ApiDemo.CrearFabrica(demo.Cadena));
        _ = otraVez.Fabrica.Server;

        Assert.Equal(7, await ContarAsync(otraVez, "equipo"));
        Assert.Equal(1, await ContarAsync(otraVez, "marca_demo"));
    }

    [Fact]
    public async Task Se_entra_como_tecnico_o_como_cliente_sin_contrasena_y_nadie_la_conoce()
    {
        await using var demo = await ApiDemo.IniciarAsync(api);
        var anonimo = demo.Fabrica.CreateClient();

        var tecnico = (await (await EntrarAsync(demo, "tecnico")).Http.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("rol").GetString();
        var (cliente, _) = await EntrarAsync(demo, "cliente");

        Assert.Equal("admin", tecnico);
        // El cliente de ejemplo ya autorizó el aviso: ve sus equipos de una vez.
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/equipos")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.PostAsync("/api/demo/entrada/otro", null)).StatusCode);

        // Las contraseñas del seed están publicadas en el repositorio: aquí no abren nada, ni por la ruta de siempre ni por dentro.
        var login = await anonimo.PostAsJsonAsync("/api/auth/login", new { correo = SeedDesarrollo.CorreoAdmin, contrasena = SeedDesarrollo.ContrasenaAdmin });
        Assert.Equal((HttpStatusCode.Forbidden, ConfiguracionDemo.CodigoBloqueada), (login.StatusCode, await CodigoAsync(login)));
        await using var ambito = demo.Fabrica.Services.CreateAsyncScope();
        var auth = ambito.ServiceProvider.GetRequiredService<ServicioAutenticacion>();
        Assert.Null(await auth.IniciarSesionAsync(SeedDesarrollo.CorreoAdmin, SeedDesarrollo.ContrasenaAdmin, CancellationToken.None));
        Assert.Null(await auth.IniciarSesionAsync(SeedDesarrollo.CorreoClienteDosEmpresas, SeedDesarrollo.ContrasenaClientes, CancellationToken.None));
    }

    [Fact]
    public async Task Cualquiera_puede_consultar_cuando_se_reinicia()
    {
        await using var demo = await ApiDemo.IniciarAsync(api, ("Demo:MinutosEntreReinicios", "30"));

        var estado = await demo.Fabrica.CreateClient().GetFromJsonAsync<EstadoDemoDto>("/api/demo", Http.Json);

        Assert.Equal(TimeSpan.FromMinutes(30), estado!.ReiniciaEn - estado.ReiniciadaEn);
        Assert.InRange(estado.ReiniciadaEn, DateTimeOffset.UtcNow.AddMinutes(-2), DateTimeOffset.UtcNow.AddMinutes(1));
    }

    /// <summary>El QR de la entrada nunca lleva a un "no encontrado": si alguien da de baja ese equipo o lo traslada, sale otro.</summary>
    [Fact]
    public async Task La_etiqueta_de_la_entrada_abre_un_equipo_que_ven_los_dos_papeles()
    {
        await using var demo = await ApiDemo.IniciarAsync(api);
        var anonimo = demo.Fabrica.CreateClient();
        HttpClient[] papeles = [(await EntrarAsync(demo, "tecnico")).Http, (await EntrarAsync(demo, "cliente")).Http];

        async Task<string> ComprobarAsync()
        {
            var etiqueta = await anonimo.GetFromJsonAsync<EtiquetaDemoDto>("/api/demo/etiqueta", Http.Json);
            Assert.Equal($"{ApiFixture.UrlFrontend}/equipos/{etiqueta!.Codigo}", EtiquetaTests.DecodificarQr(XDocument.Parse(etiqueta.Svg)));
            foreach (var http in papeles)
            {
                Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/equipos/codigo/{etiqueta.Codigo}")).StatusCode);
            }

            return etiqueta.Codigo;
        }

        Assert.Equal("VT-TREB0001", await ComprobarAsync());

        // Lo que podría hacer un visitante: pasar uno a una empresa que ese cliente no ve, y dar de baja el siguiente.
        await ApiDemo.EjecutarAsync(demo.Cadena, "UPDATE equipo SET empresa_id = (SELECT empresa_id FROM equipo WHERE codigo_qr = 'VT-ROJA0001') WHERE codigo_qr = 'VT-TREB0001'");
        Assert.Equal("VT-TREB0002", await ComprobarAsync());
        await ApiDemo.EjecutarAsync(demo.Cadena, "UPDATE equipo SET estado = 'de_baja' WHERE codigo_qr = 'VT-TREB0002'");
        Assert.Equal("VT-PATI0001", await ComprobarAsync());

        await ApiDemo.EjecutarAsync(demo.Cadena, "UPDATE equipo SET estado = 'de_baja' WHERE codigo_qr = 'VT-PATI0001'");
        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.GetAsync("/api/demo/etiqueta")).StatusCode);
    }

    /// <summary>Una ruta nueva que escriba y no diga si un visitante la puede usar falla aquí (y en la demo queda bloqueada).</summary>
    [Fact]
    public async Task Toda_ruta_que_escribe_dice_que_pasa_en_la_demo()
    {
        await using var demo = await ApiDemo.IniciarAsync(api);
        var permisos = demo.Fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["*"]).Where(m => m != "GET")
                .Select(m => (Ruta: $"{m} {e.RoutePattern.RawText!.TrimStart('/')}", e.Metadata.GetMetadata<EnDemoAttribute>()?.Permiso)))
            .ToList();

        Assert.Equal([], permisos.Where(p => p.Permiso is null).Select(p => p.Ruta));
        Assert.Equal(
            [
                "POST api/equipos", "POST api/equipos/{equipoId:guid}/correcciones", "POST api/equipos/{equipoId:guid}/servicios",
                "POST api/equipos/{equipoId:guid}/traslados", "POST api/equipos/{id:guid}/baja", "POST api/equipos/{id:guid}/confirmacion",
                "POST api/equipos/{id:guid}/rechazo", "POST api/eventos/{eventoId:guid}/interno", "POST api/servicios/{id:guid}/etapas",
            ],
            permisos.Where(p => p.Permiso == PermisoEnDemo.Registra).Select(p => p.Ruta).Order(StringComparer.Ordinal));
        Assert.Equal(
            ["POST api/auth/logout", "POST api/auth/refresh", "POST api/demo/entrada/{perfil}", "POST api/privacidad/autorizacion"],
            permisos.Where(p => p.Permiso == PermisoEnDemo.SinCupo).Select(p => p.Ruta).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Lo_bloqueado_no_pasa_ni_siquiera_para_el_tecnico()
    {
        (string Metodo, string Ruta)[] bloqueadas =
        [
            ("POST", "/api/usuarios"), ("POST", "/api/empresas"), ("POST", "/api/supresiones"), ("POST", "/api/invitaciones/aceptar"),
            ("POST", $"/api/equipos/{Guid.NewGuid()}/foto"), ("DELETE", $"/api/usuarios/{Guid.NewGuid()}"),
        ];
        await using var demo = await ApiDemo.IniciarAsync(api);
        var (http, _) = await EntrarAsync(demo, "tecnico");
        var antes = await HuellaAsync(demo);

        foreach (var (metodo, ruta) in bloqueadas)
        {
            var respuesta = await http.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), ruta) { Content = JsonContent.Create(new { }) });
            Assert.Equal((HttpStatusCode.Forbidden, ConfiguracionDemo.CodigoBloqueada), (respuesta.StatusCode, await CodigoAsync(respuesta)));
        }

        Assert.Equal(antes, await HuellaAsync(demo));
    }

    [Theory]
    [InlineData("Demo:RegistrosPorVisitante", "el máximo de cada visitante")]
    [InlineData("Demo:RegistrosPorReinicio", "ya se llenó el cupo")]
    public async Task El_cupo_de_registros_se_agota_dice_a_que_hora_vuelve_y_el_reinicio_lo_llena(string cupo, string motivo)
    {
        await using var demo = await ApiDemo.IniciarAsync(api, (cupo, "2"));
        var (http, _) = await EntrarAsync(demo, "tecnico");
        // Lo que no se guarda no gasta: tres intentos con error y los dos registros siguen cabiendo.
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsJsonAsync("/api/equipos", new { })).StatusCode);
        }

        await RegistrarEquipoAsync(demo, http);
        await RegistrarEquipoAsync(demo, http);
        var lleno = await http.PostAsJsonAsync("/api/equipos", new { });
        var problema = await lleno.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.TooManyRequests, lleno.StatusCode);
        Assert.Equal(ConfiguracionDemo.CodigoCupo, problema.GetProperty("codigo").GetString());
        Assert.Contains(motivo, problema.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.Contains($"a las {TextosPdf.Hora(demo.Estado.ReiniciaEn)}", problema.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.InRange(lleno.Headers.RetryAfter!.Delta!.Value.TotalMinutes, 100, 121);
        // Mirar sigue siendo posible.
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/equipos")).StatusCode);

        await demo.Reinicio.ReiniciarAsync(CancellationToken.None);
        await RegistrarEquipoAsync(demo, (await EntrarAsync(demo, "tecnico")).Http);
    }

    [Fact]
    public async Task Las_peticiones_por_minuto_tienen_un_limite()
    {
        await using var demo = await ApiDemo.IniciarAsync(api, ("Demo:PeticionesPorMinuto", "3"));
        var http = demo.Fabrica.CreateClient();
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/demo")).StatusCode);
        }

        var rechazada = await http.GetAsync("/api/demo");

        Assert.Equal(HttpStatusCode.TooManyRequests, rechazada.StatusCode);
        Assert.InRange(rechazada.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 60);
    }

    [Fact]
    public async Task Durante_el_reinicio_las_peticiones_nuevas_esperan_y_ninguna_da_error()
    {
        await using var demo = await ApiDemo.IniciarAsync(api);
        var (http, _) = await EntrarAsync(demo, "tecnico");
        var anonimo = demo.Fabrica.CreateClient();
        // Un candado sobre una tabla detiene el reinicio a la mitad, con la compuerta ya cerrada.
        await using var conexion = new NpgsqlConnection(demo.Cadena);
        await conexion.OpenAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();
        await using (var candado = new NpgsqlCommand("LOCK TABLE equipo IN ACCESS SHARE MODE", conexion, transaccion))
        {
            await candado.ExecuteNonQueryAsync();
        }

        var reinicio = demo.Reinicio.ReiniciarAsync(CancellationToken.None);
        var conSesionVieja = http.GetAsync("/api/equipos");
        var entrada = anonimo.PostAsync("/api/demo/entrada/tecnico", null);
        await Task.Delay(300);
        Assert.False(reinicio.IsCompleted || conSesionVieja.IsCompleted || entrada.IsCompleted);

        await transaccion.RollbackAsync();
        await reinicio;

        Assert.Equal(HttpStatusCode.Unauthorized, (await conSesionVieja).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await entrada).StatusCode);
    }

    [Fact]
    public async Task La_compuerta_espera_a_los_que_estan_dentro_y_no_mas_de_su_plazo()
    {
        var compuerta = new CompuertaDemo();
        var dentro = await compuerta.EntrarAsync(CancellationToken.None);
        var cierre = compuerta.CerrarAsync(TimeSpan.FromSeconds(30), CancellationToken.None);
        var afuera = compuerta.EntrarAsync(CancellationToken.None);
        Assert.False(cierre.IsCompleted || afuera.IsCompleted);

        dentro.Dispose();
        var cerrada = await cierre;
        Assert.Equal(1, compuerta.Ciclo);
        Assert.False(afuera.IsCompleted);
        cerrada.Dispose();
        using var lento = await afuera;

        // Uno que no sale no detiene el reinicio para siempre.
        using var forzada = await compuerta.CerrarAsync(TimeSpan.FromMilliseconds(50), CancellationToken.None);
        Assert.Equal(2, compuerta.Ciclo);
    }

    private static async Task<(HttpClient Http, string Cookie)> EntrarAsync(ApiDemo demo, string perfil)
    {
        var http = demo.Fabrica.CreateClient();
        var respuesta = await http.PostAsync($"/api/demo/entrada/{perfil}", null);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var tokens = await respuesta.Content.ReadFromJsonAsync<RespuestaTokens>(Http.Json);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens!.TokenAcceso);
        return (http, Http.RefreshDe(respuesta));
    }

    private static Task<HttpResponseMessage> RenovarAsync(ApiDemo demo, string cookie)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        peticion.Headers.Add("Cookie", $"{CookieSesion.Nombre}={cookie}");
        return demo.Fabrica.CreateClient().SendAsync(peticion);
    }

    private static async Task<EquipoDto> RegistrarEquipoAsync(ApiDemo demo, HttpClient http)
    {
        var empresa = await ApiDemo.LeerAsync<Guid>(demo.Cadena, "SELECT id FROM empresa WHERE activa ORDER BY nombre LIMIT 1");
        var respuesta = await http.PostAsJsonAsync("/api/equipos", Cuerpos.Equipo(empresa).Con("marca", "Marca del visitante"), Http.Json);
        Assert.True(respuesta.IsSuccessStatusCode, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<EquipoDto>(Http.Json))!;
    }

    private static async Task<long> AbrirServicioAsync(HttpClient http, EquipoDto equipo)
    {
        var respuesta = await http.PostAsJsonAsync($"/api/equipos/{equipo.Id}/servicios", new { loQueBuscaCliente = "Dejarlo listo (prueba)" }, Http.Json);
        Assert.True(respuesta.IsSuccessStatusCode, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("numeroOrden").GetInt64();
    }

    private static Task<long> ContarAsync(ApiDemo demo, string tabla) => ApiDemo.LeerAsync<long>(demo.Cadena, $"SELECT count(*) FROM {tabla}");

    /// <summary>Un resumen del contenido de las tablas que un visitante podría cambiar.</summary>
    private static async Task<string> HuellaAsync(ApiDemo demo)
    {
        string[] tablas = ["usuario", "empresa", "membresia", "equipo", "ficha_tecnica", "evento", "servicio", "etapa_servicio", "adjunto", "supresion", "marca_demo"];
        var partes = tablas.Select(t => $"(SELECT coalesce(md5(string_agg(x::text, '|' ORDER BY x::text)), '-') FROM {t} x)");
        return await ApiDemo.LeerAsync<string>(demo.Cadena, $"SELECT concat_ws(',', {string.Join(", ", partes)})");
    }

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString();
}
