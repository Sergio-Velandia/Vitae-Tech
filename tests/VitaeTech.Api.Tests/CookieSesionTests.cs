using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Tests.Infra;

namespace VitaeTech.Api.Tests;

/// <summary>El refresh token vive solo en la cookie HttpOnly: cómo se entrega, se rota, se revoca y se borra.</summary>
[Collection(ColeccionApi.Nombre)]
public sealed class CookieSesionTests(ApiFixture api)
{
    [Fact]
    public async Task El_login_deja_el_refresh_en_una_cookie_protegida_y_no_en_el_cuerpo()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();

        var respuesta = await api.LoginAsync(usuario.Correo, DatosDePrueba.Contrasena);
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        var tokens = await respuesta.LeerAsync<RespuestaTokens>();
        var cookie = Http.CookieDeSesion(respuesta)!;

        Assert.Equal(86, cookie.Valor.Length);
        Assert.DoesNotContain(cookie.Valor, cuerpo);
        Assert.DoesNotContain("refreshToken\"", cuerpo);
        Assert.True(cookie.Atributos.ContainsKey("httponly"), "La cookie debe ser HttpOnly.");
        Assert.True(cookie.Atributos.ContainsKey("secure"), "La cookie debe ser Secure.");
        Assert.Equal("strict", cookie.Atributos["samesite"]);
        Assert.Equal("/api/auth", cookie.Atributos["path"]);
        var expira = DateTimeOffset.Parse(cookie.Atributos["expires"], CultureInfo.InvariantCulture);
        Assert.InRange((tokens.RefreshExpiraEn - expira).Duration(), TimeSpan.Zero, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Renovar_sin_cookie_o_con_una_que_no_sirve_responde_401_y_la_borra()
    {
        foreach (var refresh in new[] { null, "esto-no-es-un-refresh-token" })
        {
            var respuesta = await api.RenovarAsync(refresh);

            Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
            AssertBorrada(Http.CookieDeSesion(respuesta));
        }
    }

    [Fact]
    public async Task Cerrar_sesion_revoca_solo_esa_sesion_y_borra_la_cookie()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var portatil = await api.IniciarSesionAsync(usuario);
        var celular = await api.IniciarSesionAsync(usuario);

        var salida = await api.CerrarSesionAsync(portatil.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, salida.StatusCode);
        AssertBorrada(Http.CookieDeSesion(salida));
        await using (var db = api.Datos.NuevoContexto())
        {
            var revocado = await db.RefreshTokens.SingleAsync(r => r.HashToken == ServicioTokens.Hashear(portatil.RefreshToken),
                TestContext.Current.CancellationToken);
            Assert.Equal("cierre_de_sesion", revocado.MotivoRevocacion);
        }

        // La otra sesión sigue viva.
        var renovadaCelular = await api.RenovarAsync(celular.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, renovadaCelular.StatusCode);

        // Si alguien guardó la cookie cerrada y la presenta, es un reuso: se revocan todas las sesiones.
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(portatil.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.RenovarAsync(Http.RefreshDe(renovadaCelular))).StatusCode);
    }

    [Fact]
    public async Task Cerrar_sesion_responde_204_sin_cookie_y_las_veces_que_haga_falta()
    {
        var usuario = await api.Datos.CrearUsuarioAsync();
        var sesion = await api.IniciarSesionAsync(usuario);

        Assert.Equal(HttpStatusCode.NoContent, (await api.CerrarSesionAsync(null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await api.CerrarSesionAsync("esto-no-es-un-refresh-token")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await api.CerrarSesionAsync(sesion.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await api.CerrarSesionAsync(sesion.RefreshToken)).StatusCode);
    }

    /// <summary>Borrar una cookie es reenviarla vacía, en la misma ruta y con una fecha pasada.</summary>
    private static void AssertBorrada(CookieRecibida? cookie)
    {
        Assert.NotNull(cookie);
        Assert.Equal(string.Empty, cookie.Valor);
        Assert.Equal("/api/auth", cookie.Atributos["path"]);
        Assert.True(DateTimeOffset.Parse(cookie.Atributos["expires"], CultureInfo.InvariantCulture) < DateTimeOffset.UtcNow);
    }
}
