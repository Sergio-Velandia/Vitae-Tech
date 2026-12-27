using Microsoft.AspNetCore.Mvc;

namespace VitaeTech.Api.Usuarios;

internal static class CuentaBorrada
{
    /// <summary>El 409 de una cuenta sin datos: no se edita, no se invita y no recibe empresas.</summary>
    public static ObjectResult DatosBorrados(this ControllerBase controlador) => controlador.Problem(
        title: "Los datos de esta cuenta se borraron", detail: "No se puede usar otra vez. Si la persona vuelve, crea una cuenta nueva con su autorización.",
        statusCode: StatusCodes.Status409Conflict);
}
