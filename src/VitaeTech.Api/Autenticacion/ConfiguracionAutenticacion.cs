using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Privacidad;

namespace VitaeTech.Api.Autenticacion;

public static class ConfiguracionAutenticacion
{
    public static IServiceCollection AddAutenticacionVitae(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<OpcionesJwt>()
            .Bind(config.GetSection(OpcionesJwt.Seccion))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
        services.AddSingleton<ServicioTokens>();
        services.AddScoped<ServicioAutenticacion>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<OpcionesJwt>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Emisor,
                    ValidAudience = jwt.Value.Audiencia,
                    IssuerSigningKey = ServicioTokens.ClaveDeFirma(jwt.Value.Clave),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = ClaimsVitae.Nombre,
                    RoleClaimType = ClaimsVitae.Rol,
                    // Sin margen: un token vencido se rechaza en el acto.
                    ClockSkew = TimeSpan.Zero,
                };
                bearer.Events = new JwtBearerEvents { OnTokenValidated = ValidarUsuarioVigenteAsync };
            });

        services.AddAuthorizationBuilder()
            // Todo endpoint exige sesión salvo los marcados con [AllowAnonymous].
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Politicas.SoloAdmin, p => p.RequireAuthenticatedUser().RequireRole(ValoresRol.Admin));

        return services;
    }

    /// <summary>
    /// Un token firmado no basta: el usuario debe seguir activo y con el mismo rol.
    /// Así desactivar a alguien corta su acceso sin esperar a que venza el token.
    /// </summary>
    private static async Task ValidarUsuarioVigenteAsync(TokenValidatedContext contexto)
    {
        var principal = contexto.Principal;
        if (!Guid.TryParse(principal?.FindFirst(ClaimsVitae.Sub)?.Value, out var id))
        {
            contexto.Fail("Token sin usuario.");
            return;
        }

        var db = contexto.HttpContext.RequestServices.GetRequiredService<VitaeDbContext>();
        var usuario = await db.Usuarios.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new { u.Rol, u.Activo, u.DatosBorradosEn })
            .SingleOrDefaultAsync(contexto.HttpContext.RequestAborted);

        var rolToken = principal!.FindFirst(ClaimsVitae.Rol)?.Value;
        if (usuario is null || !usuario.Activo || usuario.DatosBorradosEn is not null
            || rolToken != ConvertidorEnumSnakeCase<Rol>.ATexto(usuario.Rol))
        {
            contexto.Fail("Usuario no vigente.");
            return;
        }

        var autorizaciones = contexto.HttpContext.RequestServices.GetRequiredService<ServicioAutorizaciones>();
        ExigirAutorizacion.AnotarPendiente(contexto.HttpContext,
            await autorizaciones.PendienteAsync(id, usuario.Rol, contexto.HttpContext.RequestAborted));
    }
}
