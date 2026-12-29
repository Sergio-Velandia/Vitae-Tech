using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Privacidad;
using VitaeTech.Api.Tests.Infra;
using VitaeTech.Api.Usuarios;

namespace VitaeTech.Api.Tests;

/// <summary>Aviso de privacidad, política y autorización (Ley 1581, RF-21): sin la autorización vigente, un cliente no recibe datos.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed partial class PrivacidadTests(ApiFixture api)
{
    private const string Clave = "una-clave-larga-de-prueba";

    private static async Task<string?> CodigoAsync(HttpResponseMessage respuesta)
    {
        using var cuerpo = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        return cuerpo.RootElement.TryGetProperty("codigo", out var codigo) ? codigo.GetString() : null;
    }

    private static Task<HttpResponseMessage> AutorizarAsync(HttpClient http, int? versionAviso, bool acepto = true) =>
        http.PostAsJsonAsync("/api/privacidad/autorizacion", new { versionAviso, acepto }, Http.Json);

    private static async Task<RespuestaMe> YoAsync(HttpClient http) => await (await http.GetAsync("/api/auth/me")).LeerAsync<RespuestaMe>();

    /// <summary>Un cliente con un equipo, al que le falta autorizar.</summary>
    private async Task<(Usuario Cliente, Empresa Empresa, Equipo Equipo)> ClienteSinAutorizarAsync()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync(autorizado: false);
        await api.Datos.AsignarAsync(cliente, empresa);
        return (cliente, empresa, await api.Datos.CrearEquipoAsync(empresa));
    }

    [Fact]
    public async Task Sin_su_autorizacion_un_cliente_recibe_403_en_todas_las_rutas_menos_dos()
    {
        var (cliente, empresa, equipo) = await ClienteSinAutorizarAsync();
        var historial = await api.Datos.CrearHistorialCompletoAsync(equipo);
        var http = await api.ClienteComoAsync(cliente);
        var rutas = api.Fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(r => r.Metadata.GetMetadata<IAllowAnonymous>() is null).ToList();

        // La lista corta, escrita aquí: agregar una ruta obliga a decidirlo.
        Assert.Equal(["api/auth/me", "api/privacidad/autorizacion"],
            rutas.Where(r => r.Metadata.GetMetadata<SirveSinAutorizacionAttribute>() is not null).Select(r => r.RoutePattern.RawText!).Order());

        var problemas = new List<string>();
        foreach (var ruta in rutas.Where(r => r.Metadata.GetMetadata<SirveSinAutorizacionAttribute>() is null))
        {
            var metodo = ruta.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single();
            // Con sus propios ids: con su autorización, las lecturas responderían 200.
            var direccion = Parametro().Replace(ruta.RoutePattern.RawText!, p => p.Groups[1].Value switch
            {
                "codigo" => equipo.CodigoQr,
                "usuarioId" => cliente.Id.ToString(),
                "empresaId" => empresa.Id.ToString(),
                "eventoId" => historial.Servicio.Id.ToString(),
                "equipoId" => equipo.Id.ToString(),
                _ when ruta.RoutePattern.RawText!.Contains("servicios/", StringComparison.Ordinal) => historial.Servicio.Id.ToString(),
                _ when ruta.RoutePattern.RawText!.Contains("evidencias/", StringComparison.Ordinal) => historial.Evidencia.Id.ToString(),
                _ => equipo.Id.ToString(),
            });
            using var respuesta = await http.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), "/" + direccion));
            var delTecnico = ruta.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy == Politicas.SoloAdmin);
            // Una ruta del técnico responde lo mismo que a cualquier cliente.
            if (respuesta.StatusCode != HttpStatusCode.Forbidden || (!delTecnico && await CodigoAsync(respuesta) != "autorizacion_pendiente"))
            {
                problemas.Add($"{metodo} {direccion}: {(int)respuesta.StatusCode}");
            }
        }

        Assert.True(problemas.Count == 0, string.Join("\n", problemas));

        // De sí mismo recibe lo mínimo: ni siquiera el nombre de su empresa.
        var yo = await YoAsync(http);
        Assert.True(yo.AutorizacionPendiente);
        Assert.Empty(yo.Empresas);
    }

    [Fact]
    public async Task Al_autorizar_entra_y_queda_la_constancia()
    {
        var (cliente, empresa, equipo) = await ClienteSinAutorizarAsync();
        var http = await api.ClienteComoAsync(cliente);
        var aviso = await (await api.ClienteAnonimo().GetAsync("/api/privacidad")).LeerAsync<PrivacidadDto>();

        // Sin marcar la casilla, o sin decir qué leyó, no hay autorización.
        Assert.Equal(HttpStatusCode.BadRequest, (await AutorizarAsync(http, aviso.Version, acepto: false)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AutorizarAsync(http, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync($"/api/equipos/{equipo.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await AutorizarAsync(http, aviso.Version)).StatusCode);

        var yo = await YoAsync(http);
        Assert.False(yo.AutorizacionPendiente);
        Assert.Equal(empresa.Id, Assert.Single(yo.Empresas).Id);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync($"/api/equipos/{equipo.Id}")).StatusCode);

        // El técnico ve qué autorizó, cuándo y cómo. Repetirla no cambia la fecha.
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var constancia = Assert.Single((await (await admin.GetAsync($"/api/usuarios/{cliente.Id}")).LeerAsync<UsuarioDto>()).Autorizaciones);
        Assert.Equal((aviso.Version, MedioAutorizacion.AlEntrar), (constancia.VersionAviso, constancia.Medio));
        Assert.InRange(constancia.Fecha, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Equal(HttpStatusCode.NoContent, (await AutorizarAsync(http, aviso.Version)).StatusCode);
        Assert.Equal(constancia, Assert.Single((await (await admin.GetAsync($"/api/usuarios/{cliente.Id}")).LeerAsync<UsuarioDto>()).Autorizaciones));
    }

    [Fact]
    public async Task Al_tecnico_no_se_le_pide()
    {
        var tecnico = await api.Datos.CrearUsuarioAsync(Rol.Admin);
        var equipo = await api.Datos.CrearEquipoAsync(await api.Datos.CrearEmpresaAsync());
        var http = await api.ClienteComoAsync(tecnico);
        await using (var db = api.Datos.NuevoContexto())
        {
            Assert.False(await db.Autorizaciones.AnyAsync(a => a.UsuarioId == tecnico.Id, TestContext.Current.CancellationToken));
        }

        foreach (var ruta in new[] { "/api/equipos", $"/api/equipos/{equipo.Id}", $"/api/equipos/{equipo.Id}/interno", "/api/empresas", "/api/usuarios" })
        {
            Assert.Equal(HttpStatusCode.OK, (await http.GetAsync(ruta)).StatusCode);
        }

        Assert.False((await YoAsync(http)).AutorizacionPendiente);
        // Y no puede dejar una constancia que no significa nada.
        Assert.Equal(HttpStatusCode.Conflict, (await AutorizarAsync(http, await api.Datos.VersionDelAvisoAsync())).StatusCode);
    }

    [Fact]
    public async Task Crear_un_cliente_exige_declarar_que_autorizo_y_esa_declaracion_no_basta_para_entrar()
    {
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var correo = $"u-{Guid.NewGuid():N}@pruebas.test";
        object Cuerpo(bool? autorizo) => new { nombre = "Persona Ficticia", correo, contrasena = Clave, personaAutorizo = autorizo };

        var sinDeclarar = await admin.PostAsJsonAsync("/api/usuarios", new { nombre = "Persona Ficticia", correo, contrasena = Clave }, Http.Json);
        Assert.Equal(HttpStatusCode.BadRequest, sinDeclarar.StatusCode);
        Assert.Contains("PersonaAutorizo", await sinDeclarar.Content.ReadAsStringAsync());
        await using (var db = api.Datos.NuevoContexto())
        {
            Assert.False(await db.Usuarios.AnyAsync(u => u.Correo == correo, TestContext.Current.CancellationToken));
        }

        var creado = await (await admin.PostAsJsonAsync("/api/usuarios", Cuerpo(true), Http.Json)).LeerAsync<UsuarioDto>();
        Assert.Equal(MedioAutorizacion.DeclaradaPorTecnico, Assert.Single(creado.Autorizaciones).Medio);
        Assert.Equal(creado.Autorizaciones[0].Medio,
            Assert.Single((await (await admin.GetAsync($"/api/usuarios/{creado.Id}")).LeerAsync<UsuarioDto>()).Autorizaciones).Medio);

        var tokens = await (await api.LoginAsync(correo, Clave)).LeerAsync<RespuestaTokens>();
        var http = api.ClienteConToken(tokens.TokenAcceso);
        Assert.True((await YoAsync(http)).AutorizacionPendiente);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/api/equipos")).StatusCode);

        // Un segundo técnico no la necesita.
        var otroTecnico = await admin.PostAsJsonAsync("/api/usuarios",
            new { nombre = "Técnico Ficticio", correo = $"t-{Guid.NewGuid():N}@pruebas.test", rol = "admin" }, Http.Json);
        Assert.Empty((await otroTecnico.LeerAsync<UsuarioDto>()).Autorizaciones);
    }

    [Fact]
    public async Task La_invitacion_pide_la_autorizacion_y_sin_ella_no_se_gasta()
    {
        var (cliente, _, _) = await ClienteSinAutorizarAsync();
        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        var token = await InvitarAsync(admin, cliente.Id);
        var version = await api.Datos.VersionDelAvisoAsync();

        Assert.True((await ConsultarAsync(token)).PideAutorizacion);
        foreach (var (aviso, acepto) in new (int?, bool)[] { (null, false), (version, false), (null, true) })
        {
            var rechazada = await AceptarAsync(token, aviso, acepto);
            Assert.Equal(HttpStatusCode.BadRequest, rechazada.StatusCode);
            Assert.Contains("marca la casilla", await rechazada.Content.ReadAsStringAsync());
        }

        // Ni la contraseña cambió ni el enlace se gastó.
        Assert.Equal(HttpStatusCode.OK, (await api.LoginAsync(cliente.Correo, DatosDePrueba.Contrasena)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AceptarAsync(token, version, acepto: true)).StatusCode);

        var tokens = await (await api.LoginAsync(cliente.Correo, Clave)).LeerAsync<RespuestaTokens>();
        Assert.False((await YoAsync(api.ClienteConToken(tokens.TokenAcceso))).AutorizacionPendiente);
        var constancias = (await (await admin.GetAsync($"/api/usuarios/{cliente.Id}")).LeerAsync<UsuarioDto>()).Autorizaciones;
        Assert.Equal((version, MedioAutorizacion.Invitacion), (constancias.Single().VersionAviso, constancias.Single().Medio));

        // Quien ya autorizó y solo olvidó la contraseña no la da otra vez.
        var otro = await InvitarAsync(admin, cliente.Id);
        Assert.False((await ConsultarAsync(otro)).PideAutorizacion);
        Assert.Equal(HttpStatusCode.NoContent, (await AceptarAsync(otro, null, acepto: false)).StatusCode);

        // Un enlace gastado responde lo mismo al consultarlo que al usarlo.
        var gastado = await api.ClienteAnonimo().PostAsJsonAsync("/api/invitaciones/consulta", new { token = otro }, Http.Json);
        Assert.Equal(HttpStatusCode.BadRequest, gastado.StatusCode);
        Assert.Contains("no es válido o ya venció", await gastado.Content.ReadAsStringAsync());

        // Al técnico que olvidó la suya no se le pide.
        var tecnico = await api.Datos.CrearUsuarioAsync(Rol.Admin);
        var delTecnico = await InvitarAsync(admin, tecnico.Id);
        Assert.False((await ConsultarAsync(delTecnico)).PideAutorizacion);
        Assert.Equal(HttpStatusCode.NoContent, (await AceptarAsync(delTecnico, null, acepto: false)).StatusCode);
    }

    [Fact]
    public async Task Un_cambio_importante_se_vuelve_a_autorizar_y_una_correccion_de_redaccion_no()
    {
        var empresa = await api.Datos.CrearEmpresaAsync();
        var cliente = await api.Datos.CrearUsuarioAsync();
        await api.Datos.AsignarAsync(cliente, empresa);
        var http = await api.ClienteComoAsync(cliente);
        async Task<HttpStatusCode> EquiposAsync() => (await http.GetAsync("/api/equipos")).StatusCode;
        Assert.Equal(HttpStatusCode.OK, await EquiposAsync());

        await PublicarAsync(pideAceptar: false);
        Assert.Equal(HttpStatusCode.OK, await EquiposAsync());

        var leida = await api.Datos.VersionDelAvisoAsync();
        var nueva = await PublicarAsync(pideAceptar: true);
        Assert.Equal(HttpStatusCode.Forbidden, await EquiposAsync());
        Assert.True((await YoAsync(http)).AutorizacionPendiente);

        // Quien estaba leyendo la anterior no autoriza la nueva sin verla, ni una que no existe.
        foreach (var version in new[] { leida, nueva + 50 })
        {
            var vieja = await AutorizarAsync(http, version);
            Assert.Equal(HttpStatusCode.Conflict, vieja.StatusCode);
            Assert.Equal("aviso_cambio", await CodigoAsync(vieja));
        }

        // Una corrección de redacción posterior no invalida lo que está leyendo.
        await PublicarAsync(pideAceptar: false);
        Assert.Equal(HttpStatusCode.NoContent, (await AutorizarAsync(http, nueva)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await EquiposAsync());
    }

    [Fact]
    public async Task Un_aviso_publicado_y_una_autorizacion_no_se_cambian_ni_se_borran()
    {
        var cliente = await api.Datos.CrearUsuarioAsync();
        await using var conexion = new NpgsqlConnection(api.CadenaConexion);
        await conexion.OpenAsync(TestContext.Current.CancellationToken);
        async Task<string> RechazadoAsync(string sql)
        {
            await using var comando = new NpgsqlCommand(sql, conexion);
            return (await Assert.ThrowsAsync<PostgresException>(() => comando.ExecuteNonQueryAsync())).MessageText;
        }

        foreach (var sql in new[]
        {
            "UPDATE aviso_publicado SET aviso = 'Otro texto' WHERE version = 1",
            "UPDATE aviso_publicado SET pide_aceptar = false WHERE version = 1",
            "DELETE FROM aviso_publicado",
            $"UPDATE autorizacion SET fecha = now() WHERE usuario_id = '{cliente.Id}'",
            $"DELETE FROM autorizacion WHERE usuario_id = '{cliente.Id}'",
        })
        {
            Assert.Contains("Vitae Tech no permite", await RechazadoAsync(sql));
        }

        // Ni se publica un texto con la huella de otro.
        Assert.Contains("ck_aviso_publicado_huella", await RechazadoAsync("""
            INSERT INTO aviso_publicado (version, edicion, aviso, politica, responsable, huella, publicado_en, pide_aceptar)
            SELECT max(version) + 1, 1, 'Un texto', 'Otro', 'Nadie', repeat('a', 64), now(), true FROM aviso_publicado
            """));

        await using var db = api.Datos.NuevoContexto();
        Assert.All(await db.AvisosPublicados.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken),
            a => Assert.Equal(a.Huella, EdicionesPrivacidad.HuellaDe(a.Aviso, a.Politica)));
    }

    /// <summary>Sin cuenta también se lee la política, y se sabe a quién escribir, qué decir y cuánto tarda.</summary>
    [Fact]
    public async Task La_politica_se_lee_sin_sesion_y_dice_como_pedir_el_borrado()
    {
        var anonimo = api.ClienteAnonimo();
        var primera = await (await anonimo.GetAsync("/api/privacidad?version=1")).LeerAsync<PrivacidadDto>();

        Assert.Equal((ApiFixture.Tecnico.NombreComercial, ApiFixture.Tecnico.Correo), (primera.Responsable, primera.Correo));
        foreach (var texto in new[] { primera.Aviso, primera.Politica })
        {
            Assert.StartsWith("> Borrador, pendiente de revisión por una persona calificada.", texto);
            Assert.Contains(ApiFixture.Tecnico.Correo, texto);
            Assert.DoesNotContain("{", texto);
        }

        foreach (var parte in new[]
        {
            "15 días hábiles", "10 días hábiles", "No necesitas tener cuenta", "Di quién eres, qué pides", "nadie puede leerla ni recuperarla",
        })
        {
            Assert.Contains(parte, primera.Politica);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await anonimo.GetAsync("/api/privacidad?version=9999")).StatusCode);
    }

    private static readonly string[] _reservados =
        [ApiFixture.Tecnico.Nit!, ApiFixture.Tecnico.Telefono, ApiFixture.Tecnico.Domicilio!, ApiFixture.Tecnico.Direccion!];

    /// <summary>La lee cualquiera: sin activarlos, el NIT, el teléfono, la ciudad y la dirección no salen, tampoco en una versión anterior.</summary>
    [Fact]
    public async Task La_politica_publica_no_dice_los_datos_del_tecnico_que_no_se_activaron()
    {
        var t = ApiFixture.Tecnico;
        // Como se publicó la primera edición, con todo.
        var antigua = $"""
            > Borrador, pendiente de revisión por una persona calificada.

            - Nombre: {t.NombreComercial}, NIT {t.Nit}
            - Domicilio: {t.Domicilio}
            - Dirección: {t.Direccion}
            - Correo: {t.Correo}
            - Teléfono: {t.Telefono}

            Escribe a {t.Correo} o llama al {t.Telefono}. No necesitas tener cuenta.
            """.ReplaceLineEndings("\n");
        var version = await PublicarAsync(pideAceptar: false, antigua);

        foreach (var ruta in new[] { "/api/privacidad", "/api/privacidad?version=1", $"/api/privacidad?version={version}" })
        {
            var publico = await (await api.ClienteAnonimo().GetAsync(ruta)).LeerAsync<PrivacidadDto>();
            Assert.Null(publico.Telefono);
            Assert.All(_reservados, dato => Assert.DoesNotContain(dato, publico.Aviso + publico.Politica, StringComparison.Ordinal));
        }

        var recortada = (await (await api.ClienteAnonimo().GetAsync($"/api/privacidad?version={version}")).LeerAsync<PrivacidadDto>()).Politica;
        Assert.StartsWith("> De esta versión no se muestran algunos datos", recortada);
        Assert.Contains($"- Nombre: {t.NombreComercial}\n- Correo: {t.Correo}\n\nEscribe a {t.Correo}. No necesitas", recortada);
        // Lo guardado no cambia: es la prueba de lo que se publicó.
        await using var db = api.Datos.NuevoContexto();
        Assert.Equal(antigua, (await db.AvisosPublicados.AsNoTracking().SingleAsync(a => a.Version == version)).Politica);
    }

    [Fact]
    public void Cada_dato_del_tecnico_se_activa_por_separado_y_no_obliga_a_autorizar_de_nuevo()
    {
        OpcionesTecnico Con(Action<OpcionesTecnico> activar)
        {
            var t = ApiFixture.Tecnico;
            var copia = new OpcionesTecnico
            {
                NombreComercial = t.NombreComercial,
                Telefono = t.Telefono,
                Correo = t.Correo,
                Nit = t.Nit,
                Domicilio = t.Domicilio,
                Direccion = t.Direccion,
            };
            activar(copia);
            return copia;
        }

        AvisoPublicado? Publicar(AvisoPublicado? anterior, OpcionesTecnico tecnico) => PublicadorAvisos.Siguiente(anterior, EdicionesPrivacidad.Todas,
            EdicionesPrivacidad.Aviso, EdicionesPrivacidad.Politica, tecnico, DateTimeOffset.UtcNow);

        var sinActivar = Publicar(null, Con(_ => { }))!;
        Assert.All(_reservados, dato => Assert.DoesNotContain(dato, sinActivar.Aviso + sinActivar.Politica, StringComparison.Ordinal));
        foreach (var (activar, dato) in new (Action<OpcionesTecnico>, string)[]
        {
            (t => t.MostrarNit = true, ApiFixture.Tecnico.Nit!),
            (t => t.MostrarTelefono = true, ApiFixture.Tecnico.Telefono),
            (t => t.MostrarDomicilio = true, ApiFixture.Tecnico.Domicilio!),
            (t => t.MostrarDireccion = true, ApiFixture.Tecnico.Direccion!),
        })
        {
            var tecnico = Con(activar);
            var activado = Publicar(sinActivar, tecnico)!;
            Assert.Equal([dato], _reservados.Where(d => activado.Politica.Contains(d, StringComparison.Ordinal)));
            Assert.False(activado.PideAceptar);
            // Lo activado se entrega tal cual, y al desactivarlo se deja de entregar.
            Assert.Equal(activado.Politica, PublicadorAvisos.ParaMostrar(activado.Politica, tecnico));
            Assert.DoesNotContain(dato, PublicadorAvisos.ParaMostrar(activado.Politica, ApiFixture.Tecnico), StringComparison.Ordinal);
        }
    }

    // Lo que decide qué se publica, sin base de datos.

    private static readonly Edicion[] _unaEdicion = [new(1, true, EdicionesPrivacidad.HuellaDe("Aviso de {nombre}", "Política. {responsable} {telefono}"))];

    private static AvisoPublicado? Siguiente(AvisoPublicado? anterior, IReadOnlyList<Edicion> ediciones, OpcionesTecnico tecnico,
        string aviso = "Aviso de {nombre}") =>
        PublicadorAvisos.Siguiente(anterior, ediciones, aviso, "Política. {responsable} {telefono}", tecnico, DateTimeOffset.UtcNow);

    private static OpcionesTecnico Tecnico(string nombre = "Taller Uno", string telefono = "601 555 0100") =>
        new() { NombreComercial = nombre, Telefono = telefono, Correo = "uno@pruebas.test", MostrarTelefono = true };

    [Fact]
    public void Los_textos_del_codigo_son_los_de_su_edicion()
    {
        // Si falla, alguien cambió el aviso o la política sin publicar una edición nueva.
        Assert.Equal(EdicionesPrivacidad.Todas[^1].Huella, EdicionesPrivacidad.HuellaDe(EdicionesPrivacidad.Aviso, EdicionesPrivacidad.Politica));
        Assert.Equal(Enumerable.Range(1, EdicionesPrivacidad.Todas.Count), EdicionesPrivacidad.Todas.Select(e => e.Numero));
        Assert.True(EdicionesPrivacidad.Todas[0].PideAceptar);
    }

    [Fact]
    public void Cambiar_un_texto_sin_edicion_nueva_no_publica_nada_y_dice_que_hacer()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Siguiente(null, _unaEdicion, Tecnico(), aviso: "Otro aviso de {nombre}"));

        Assert.Contains(EdicionesPrivacidad.HuellaDe("Otro aviso de {nombre}", "Política. {responsable} {telefono}"), error.Message);
    }

    [Fact]
    public void Solo_se_publica_lo_que_cambia_y_se_pide_de_nuevo_solo_si_importa()
    {
        var primera = Siguiente(null, _unaEdicion, Tecnico())!;
        Assert.Equal((1, 1, true), (primera.Version, primera.Edicion, primera.PideAceptar));
        Assert.Equal("Política. | Nombre | Taller Uno |\n| Correo | uno@pruebas.test |\n| Teléfono | 601 555 0100 | 601 555 0100", primera.Politica);
        Assert.Null(Siguiente(primera, _unaEdicion, Tecnico()));

        // Otro teléfono se publica, pero no obliga a nadie. Otro responsable sí: se había autorizado al anterior.
        var otroTelefono = Siguiente(primera, _unaEdicion, Tecnico(telefono: "601 555 0199"))!;
        Assert.Equal((2, false), (otroTelefono.Version, otroTelefono.PideAceptar));
        Assert.True(Siguiente(otroTelefono, _unaEdicion, Tecnico(nombre: "Taller Dos", telefono: "601 555 0199"))!.PideAceptar);

        // Una edición importante intermedia no se pierde porque la última sea de redacción.
        const string Tercero = "Tercer aviso de {nombre}";
        Edicion[] tres = [_unaEdicion[0], new(2, true, "no se publicó aquí"), new(3, false, EdicionesPrivacidad.HuellaDe(Tercero, "Política. {responsable} {telefono}"))];
        Assert.True(Siguiente(primera, tres, Tecnico(), Tercero)!.PideAceptar);
        Edicion[] redaccion = [_unaEdicion[0], new(2, false, tres[2].Huella)];
        Assert.False(Siguiente(primera, redaccion, Tecnico(), Tercero)!.PideAceptar);

        // Volver a una API vieja no despublica lo nuevo.
        var publicada = Siguiente(primera, redaccion, Tecnico(), Tercero)!;
        Assert.Null(Siguiente(publicada, _unaEdicion, Tecnico()));
    }

    /// <summary>Publica en la base una versión más, como si hubiera salido una edición nueva.</summary>
    private async Task<int> PublicarAsync(bool pideAceptar, string? politica = null)
    {
        await using var db = api.Datos.NuevoContexto();
        var ultima = await db.AvisosPublicados.AsNoTracking().OrderByDescending(a => a.Version).FirstAsync();
        var aviso = $"{ultima.Aviso}\n\nVersión de prueba {ultima.Version + 1}.";
        db.AvisosPublicados.Add(new AvisoPublicado
        {
            Version = ultima.Version + 1,
            Edicion = ultima.Edicion,
            Aviso = aviso,
            Politica = politica ?? ultima.Politica,
            Responsable = ultima.Responsable,
            Huella = EdicionesPrivacidad.HuellaDe(aviso, politica ?? ultima.Politica),
            PublicadoEn = DateTimeOffset.UtcNow,
            PideAceptar = pideAceptar,
        });
        await db.SaveChangesAsync();
        return ultima.Version + 1;
    }

    private static async Task<string> InvitarAsync(HttpClient admin, Guid usuarioId)
    {
        var enlace = (await (await admin.PostAsync($"/api/usuarios/{usuarioId}/invitacion", null)).LeerAsync<InvitacionDto>()).Enlace;
        return enlace[(enlace.IndexOf("#token=", StringComparison.Ordinal) + 7)..];
    }

    private async Task<InvitacionConsultada> ConsultarAsync(string token) =>
        await (await api.ClienteAnonimo().PostAsJsonAsync("/api/invitaciones/consulta", new { token }, Http.Json)).LeerAsync<InvitacionConsultada>();

    private Task<HttpResponseMessage> AceptarAsync(string token, int? versionAviso, bool acepto) =>
        api.ClienteAnonimo().PostAsJsonAsync("/api/invitaciones/aceptar", new { token, contrasena = Clave, versionAviso, acepto }, Http.Json);

    [GeneratedRegex(@"\{(\w+)(?::\w+)?\}")]
    private static partial Regex Parametro();
}
