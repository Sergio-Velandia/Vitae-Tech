using System.Security.Claims;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Acceso;

/// <summary>
/// Política de acceso por empresa (componente del C4): traduce el usuario del JWT a un alcance.
/// Es el ÚNICO lugar donde se decide que el admin ve todo.
/// </summary>
public sealed class ContextoUsuarioHttp(IHttpContextAccessor http) : IContextoUsuario
{
    private ClaimsPrincipal? Principal => http.HttpContext?.User;

    public Guid? UsuarioId =>
        Guid.TryParse(Principal?.FindFirstValue(ClaimsVitae.Sub), out var id) ? id : null;

    public AlcanceDatos Alcance
    {
        get
        {
            if (Principal?.Identity?.IsAuthenticated != true || UsuarioId is null)
            {
                return AlcanceDatos.Ninguno;
            }

            return Principal.FindFirstValue(ClaimsVitae.Rol) switch
            {
                // Decisión explícita: el admin (técnico) no pertenece a empresas y las ve todas.
                ValoresRol.Admin => AlcanceDatos.Total,
                ValoresRol.Cliente => AlcanceDatos.Empresas,
                _ => AlcanceDatos.Ninguno,
            };
        }
    }
}
