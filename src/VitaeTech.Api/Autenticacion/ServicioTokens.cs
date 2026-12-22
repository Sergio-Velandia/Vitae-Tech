using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Autenticacion;

/// <summary>Emite tokens de acceso (JWT), genera refresh tokens aleatorios y deriva el sucesor de cada uno.</summary>
public sealed class ServicioTokens(IOptions<OpcionesJwt> opciones, TimeProvider reloj)
{
    private readonly OpcionesJwt _opciones = opciones.Value;

    // Clave propia para los sucesores: la misma clave no debe firmar los JWT y derivar refresh tokens.
    private readonly byte[] _claveSucesor = HKDF.DeriveKey(HashAlgorithmName.SHA256,
        Encoding.UTF8.GetBytes(opciones.Value.Clave), 32, info: "vitae-tech/refresh-sucesor"u8.ToArray());

    public (string Token, DateTimeOffset ExpiraEn) CrearTokenAcceso(Usuario usuario)
    {
        var ahora = reloj.GetUtcNow();
        var expira = ahora.AddMinutes(_opciones.MinutosTokenAcceso);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _opciones.Emisor,
            Audience = _opciones.Audiencia,
            IssuedAt = ahora.UtcDateTime,
            NotBefore = ahora.UtcDateTime,
            Expires = expira.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(ClaimsVitae.Sub, usuario.Id.ToString()),
                new Claim(ClaimsVitae.Rol, ConvertidorEnumSnakeCase<Rol>.ATexto(usuario.Rol)),
                new Claim(ClaimsVitae.Nombre, usuario.Nombre),
                new Claim(ClaimsVitae.Correo, usuario.Correo),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
            SigningCredentials = new SigningCredentials(ClaveDeFirma(_opciones.Clave), SecurityAlgorithms.HmacSha256),
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expira);
    }

    /// <summary>Genera un refresh token (64 bytes aleatorios) y devuelve el valor en claro y su hash.</summary>
    public (string Valor, string Hash, DateTimeOffset ExpiraEn) CrearRefreshToken()
    {
        var valor = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
        return (valor, Hashear(valor), VencimientoRefresh());
    }

    /// <summary>
    /// El refresh token que reemplaza a <paramref name="valor"/>. Siempre es el mismo para el mismo token: así se puede
    /// repetir una respuesta perdida sin crear otra sesión y sin guardar ningún token en claro. Quien tenga el token
    /// viejo no puede calcularlo, porque hace falta la clave del servidor.
    /// </summary>
    public string SucesorDe(string valor) =>
        Base64UrlEncoder.Encode(HMACSHA512.HashData(_claveSucesor, Encoding.UTF8.GetBytes(valor)));

    public DateTimeOffset VencimientoRefresh() => reloj.GetUtcNow().AddDays(_opciones.DiasRefreshToken);

    public static string Hashear(string valor) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(valor)));

    public static SymmetricSecurityKey ClaveDeFirma(string clave) => new(Encoding.UTF8.GetBytes(clave));
}
