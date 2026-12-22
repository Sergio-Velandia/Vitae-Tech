using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

[Collection(ColeccionApi.Nombre)]
public sealed class AutenticacionTests(ApiFixture api)
{
    [Fact]
    public async Task Login_correcto_entrega_tokens_y_me_muestra_las_empresas_del_cliente()
    {
        var cliente = await api.Datos.CrearUsuarioAsync();
        var a = await api.Datos.CrearEmpresaAsync();
        var c = await api.Datos.CrearEmpresaAsync();
        await api.Datos.AsignarAsync(cliente, a, c);

        var tokens = await api.IniciarSesionAsync(cliente);
        Assert.False(string.IsNullOrWhiteSpace(tokens.TokenAcceso));
        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));

        var me = await (await api.ClienteConToken(tokens.TokenAcceso).GetAsync("/api/auth/me")).LeerAsync<RespuestaMe>();
        Assert.Equal(cliente.Id, me.Id);
        Assert.Equal(Rol.Cliente, me.Rol);
        Assert.Equal(new[] { a.Id, c.Id }.Order(), me.Empresas.Select(e => e.Id).Order());
    }

    [Fact]
    public async Task Me_del_admin_no_trae_empresas()
    {
        var cliente = await api.ClienteComoAsync(api.Datos.Admin);
        var me = await (await cliente.GetAsync("/api/auth/me")).LeerAsync<RespuestaMe>();
        Assert.Equal(Rol.Admin, me.Rol);
        Assert.Empty(me.Empresas);
    }

    [Fact]
    public async Task Clave_incorrecta_y_correo_inexistente_dan_el_mismo_401_y_el_mismo_mensaje()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();

        var claveMala = await api.LoginAsync(usuario.Correo, "no-es-la-contrasena");
        var correoInexistente = await api.LoginAsync($"nadie-{Guid.NewGuid():N}@pruebas.test", DatosDePrueba.Contrasena);

        Assert.Equal(HttpStatusCode.Unauthorized, claveMala.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, correoInexistente.StatusCode);
        var p1 = await claveMala.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json);
        var p2 = await correoInexistente.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json);
        Assert.Equal(p1!.Title, p2!.Title);
        Assert.Equal(p1.Detail, p2.Detail);
    }

    [Fact]
    public async Task Usuario_inactivo_no_puede_iniciar_sesion()
    {
        var inactivo = await api.Datos.CrearUsuarioAsync(activo: false);
        var respuesta = await api.LoginAsync(inactivo.Correo, DatosDePrueba.Contrasena);
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal(await MensajeDeCredencialesMalasAsync(), (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json))!.Detail);
    }

    [Fact]
    public async Task Usuario_con_datos_borrados_no_puede_iniciar_sesion()
    {
        var borrado = await api.Datos.CrearUsuarioAsync(datosBorradosEn: DateTimeOffset.UtcNow);
        var respuesta = await api.LoginAsync(borrado.Correo, DatosDePrueba.Contrasena);
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/me")]
    [InlineData("/api/equipos")]
    [InlineData("/api/empresas")]
    public async Task Sin_token_responde_401(string ruta)
    {
        var respuesta = await api.ClienteAnonimo().GetAsync(ruta);
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Token_vencido_responde_401()
    {
        var admin = api.Datos.Admin;
        var vencido = FirmarToken(admin, ApiFixture.ClaveJwtPruebas, expira: DateTime.UtcNow.AddMinutes(-1));

        var respuesta = await api.ClienteConToken(vencido).GetAsync("/api/equipos");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Token_firmado_con_otra_clave_responde_401()
    {
        var falso = FirmarToken(api.Datos.Admin, "otra-clave-que-no-es-la-del-servidor-1234567890", DateTime.UtcNow.AddMinutes(10));
        var respuesta = await api.ClienteConToken(falso).GetAsync("/api/equipos");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Desactivar_al_usuario_invalida_su_token_vigente()
    {
        var cliente = await api.Datos.CrearUsuarioAsync();
        var http = await api.ClienteComoAsync(cliente);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/auth/me")).StatusCode);

        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/usuarios/{cliente.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Refresh_rota_el_token_y_el_anterior_ya_no_sirve()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var inicial = await api.IniciarSesionAsync(usuario);

        var respuesta = await api.RenovarAsync(inicial.RefreshToken);
        var renovada = await respuesta.LeerAsync<RespuestaTokens>();
        Assert.NotEqual(inicial.RefreshToken, Http.RefreshDe(respuesta));

        var me = await api.ClienteConToken(renovada.TokenAcceso).GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Reusar_un_refresh_token_rotado_revoca_toda_la_cadena_del_usuario()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var sesionA = await api.IniciarSesionAsync(usuario);   // por ejemplo, el portátil
        var sesionB = await api.IniciarSesionAsync(usuario);   // por ejemplo, el celular

        var rotada = Http.RefreshDe(await api.RenovarAsync(sesionA.RefreshToken));

        // Alguien presenta el refresh token viejo pasado el margen: reuso.
        await EnvejecerRotacionAsync(sesionA.RefreshToken, ServicioAutenticacion.MargenReintento + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(sesionA.RefreshToken)).StatusCode);

        // Se revocó todo: ni el sucesor legítimo ni la otra sesión pueden renovar.
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(rotada)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(sesionB.RefreshToken)).StatusCode);

        await using var db = api.Datos.NuevoContexto();
        var activos = await db.RefreshTokens.CountAsync(r => r.UsuarioId == usuario.Id && r.RevocadoEn == null);
        Assert.Equal(0, activos);
    }

    [Fact]
    public async Task Tras_un_robo_abrir_otro_dispositivo_con_su_cookie_revocada_no_cierra_la_sesion_nueva()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var robada = await api.IniciarSesionAsync(usuario);
        var portatil = await api.IniciarSesionAsync(usuario);
        await RobarAsync(robada.RefreshToken);

        // La persona entra de nuevo en el celular y después abre el portátil, que guardaba su cookie: más de una vez.
        var celular = await api.IniciarSesionAsync(usuario);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(portatil.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(portatil.RefreshToken)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(celular.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Un_token_gastado_sigue_cerrando_todo_despues_de_un_cierre_anterior()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var robada = await api.IniciarSesionAsync(usuario);
        await RobarAsync(robada.RefreshToken);
        var celular = await api.IniciarSesionAsync(usuario);

        // El ladrón insiste con el mismo token.
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(robada.RefreshToken)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(celular.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Ocho_renovaciones_a_la_vez_con_el_mismo_token_dan_una_sola_sesion()
    {
        const int peticiones = 8;
        var usuario = await api.Datos.CrearUsuarioAsync();
        var inicial = await api.IniciarSesionAsync(usuario);

        // Todas llegan a la base antes de que alguna canjee el token.
        api.Barrera.ArmarParaComando(sql => sql.Contains("FROM refresh_token"), peticiones);
        var respuestas = await Task.WhenAll(Enumerable.Range(0, peticiones).Select(_ => api.RenovarAsync(inicial.RefreshToken)));

        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var sucesor = Assert.Single(respuestas.Select(Http.RefreshDe).Distinct());
        await using (var db = api.Datos.NuevoContexto())
        {
            var cadena = await db.RefreshTokens.Where(r => r.UsuarioId == usuario.Id).ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(2, cadena.Count);
            var activo = Assert.Single(cadena, r => r.RevocadoEn == null);
            Assert.Equal(ServicioTokens.Hashear(sucesor), activo.HashToken);
            Assert.Equal(activo.Id, Assert.Single(cadena, r => r.RevocadoEn != null).ReemplazadoPorId);
        }

        // La única sesión sigue sirviendo: nada de esto se tomó como robo.
        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(sucesor)).StatusCode);
    }

    [Fact]
    public async Task Si_la_respuesta_se_pierde_repetir_el_token_recupera_la_misma_sesion()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var inicial = await api.IniciarSesionAsync(usuario);
        var otra = await api.IniciarSesionAsync(usuario);

        var perdida = Http.RefreshDe(await api.RenovarAsync(inicial.RefreshToken));
        var recarga = await api.RenovarAsync(inicial.RefreshToken);
        var tokens = await recarga.LeerAsync<RespuestaTokens>();

        Assert.Equal(perdida, Http.RefreshDe(recarga));
        Assert.Equal(HttpStatusCode.OK, (await api.ClienteConToken(tokens.TokenAcceso).GetAsync("/api/auth/me")).StatusCode);

        // Aunque el sucesor también se haya rotado: se entrega el último de la cadena.
        var ultimo = Http.RefreshDe(await api.RenovarAsync(perdida));
        Assert.Equal(ultimo, Http.RefreshDe(await api.RenovarAsync(inicial.RefreshToken)));

        // Ninguna sesión se cerró.
        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(ultimo)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(otra.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Repetir_el_token_dentro_del_margen_no_revive_una_sesion_cerrada()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var inicial = await api.IniciarSesionAsync(usuario);
        var otra = await api.IniciarSesionAsync(usuario);
        var sucesor = Http.RefreshDe(await api.RenovarAsync(inicial.RefreshToken));

        // La respuesta se perdió y el navegador cierra sesión con el token viejo: se cierra la sesión viva.
        Assert.Equal(HttpStatusCode.NoContent, (await api.CerrarSesionAsync(inicial.RefreshToken)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(inicial.RefreshToken)).StatusCode);
        await using (var db = api.Datos.NuevoContexto())
        {
            var cerrado = await db.RefreshTokens.SingleAsync(r => r.HashToken == ServicioTokens.Hashear(sucesor), TestContext.Current.CancellationToken);
            Assert.Equal("cierre_de_sesion", cerrado.MotivoRevocacion);
        }

        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(otra.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Repetir_el_token_dentro_del_margen_no_sirve_si_la_cuenta_se_desactivo()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var inicial = await api.IniciarSesionAsync(usuario);
        await api.RenovarAsync(inicial.RefreshToken);

        var admin = await api.ClienteComoAsync(api.Datos.Admin);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/usuarios/{usuario.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(inicial.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_token_inventado_responde_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync("esto-no-es-un-refresh-token")).StatusCode);
    }

    /// <summary>Canjea el token y lo vuelve a presentar pasado el margen: se detecta el robo y se cierra todo.</summary>
    private async Task RobarAsync(string refreshToken)
    {
        Assert.Equal(HttpStatusCode.OK, (await api.RenovarAsync(refreshToken)).StatusCode);
        await EnvejecerRotacionAsync(refreshToken, ServicioAutenticacion.MargenReintento + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(refreshToken)).StatusCode);
    }

    /// <summary>Corre hacia atrás la hora en que se rotó un token, como si hubiera pasado ese tiempo.</summary>
    private async Task EnvejecerRotacionAsync(string refreshToken, TimeSpan tiempo)
    {
        var hash = ServicioTokens.Hashear(refreshToken);
        await using var db = api.Datos.NuevoContexto();
        var filas = await db.RefreshTokens.Where(r => r.HashToken == hash && r.RevocadoEn != null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevocadoEn, r => r.RevocadoEn - tiempo));
        Assert.Equal(1, filas);
    }

    private async Task<string?> MensajeDeCredencialesMalasAsync()
    {
        var respuesta = await api.LoginAsync($"nadie-{Guid.NewGuid():N}@pruebas.test", "x");
        return (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Http.Json))!.Detail;
    }

    private static string FirmarToken(Usuario usuario, string clave, DateTime expira) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "vitae-tech",
            Audience = "vitae-tech-api",
            IssuedAt = expira.AddMinutes(-15),
            NotBefore = expira.AddMinutes(-15),
            Expires = expira,
            Claims = new Dictionary<string, object>
            {
                [ClaimsVitae.Sub] = usuario.Id.ToString(),
                [ClaimsVitae.Rol] = usuario.Rol == Rol.Admin ? ValoresRol.Admin : ValoresRol.Cliente,
            },
            SigningCredentials = new SigningCredentials(ServicioTokens.ClaveDeFirma(clave), SecurityAlgorithms.HmacSha256),
        });
}
