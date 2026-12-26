using Microsoft.AspNetCore.Mvc;

namespace VitaeTech.Api.Validacion;

/// <summary>
/// Editar desde una pantalla vieja: quien cambia algo envía la versión que estaba viendo y, si ya no es la vigente, recibe un
/// 409 en lugar de pisar lo que otra persona guardó. La versión es el <c>xmin</c> de PostgreSQL, que cambia con cada
/// escritura de la fila; EF Core la vuelve a comparar en el UPDATE, por si dos peticiones llegan a la vez.
/// </summary>
internal static class VersionDesactualizada
{
    /// <summary>En <c>codigo</c> del 409: la app lo usa para mostrar qué cambió sin perder lo escrito.</summary>
    public const string Codigo = "version_desactualizada";

    /// <summary>Mensaje del 400 cuando falta la versión. Es obligatoria: si fuera opcional, olvidarla apagaría la protección.</summary>
    public const string Falta = "Falta la versión de los datos que estabas viendo. Vuelve a cargarlos y repite el cambio.";

    /// <param name="controlador">Quien responde.</param>
    /// <param name="titulo">Qué cambió: "El equipo cambió".</param>
    public static ObjectResult CambioEntreTanto(this ControllerBase controlador, string titulo) =>
        controlador.Problem(title: titulo,
            detail: "Alguien guardó otros cambios después de que abriste estos datos. Vuelve a cargarlos, revisa qué cambió y repite el tuyo.",
            statusCode: StatusCodes.Status409Conflict, extensions: new Dictionary<string, object?> { ["codigo"] = Codigo });

    public static ObjectResult EquipoCambio(this ControllerBase controlador) => controlador.CambioEntreTanto("El equipo cambió");
}
