namespace VitaeTech.Api.Autenticacion;

/// <summary>
/// El refresh token viaja solo en una cookie: HttpOnly (el JavaScript de la página no la lee, así que un XSS no se la
/// lleva), Secure (solo por https; los navegadores tratan http://localhost como seguro), SameSite=Strict (otro sitio
/// no puede hacer que el navegador la envíe) y limitada a /api/auth, el único lugar donde se usa. Ver docs/decisiones.md.
/// </summary>
public static class CookieSesion
{
    public const string Nombre = "vitae_sesion";
    public const string Ruta = "/api/auth";

    /// <summary>Longitud máxima que se acepta; un refresh token real mide 86 (64 bytes en base64url, que no necesita escaparse en una cookie).</summary>
    private const int LongitudMaxima = 200;

    public static void Escribir(HttpResponse respuesta, string refreshToken, DateTimeOffset expira) =>
        respuesta.Cookies.Append(Nombre, refreshToken, Opciones(expira));

    public static void Borrar(HttpResponse respuesta) => respuesta.Cookies.Delete(Nombre, Opciones(null));

    public static string? Leer(HttpRequest peticion) =>
        peticion.Cookies.TryGetValue(Nombre, out var valor) && !string.IsNullOrWhiteSpace(valor) && valor.Length <= LongitudMaxima
            ? valor
            : null;

    private static CookieOptions Opciones(DateTimeOffset? expira) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Ruta,
        Expires = expira,
        IsEssential = true,
    };
}
