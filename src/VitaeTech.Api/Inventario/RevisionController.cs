using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Inventario;

/// <summary>
/// Lo que decide el estado de un equipo ya registrado: confirmarlo, rechazarlo o darlo de baja. Cada decisión deja su
/// evento. El aislamiento por empresa lo aplica el filtro global de <see cref="VitaeDbContext"/>.
/// </summary>
[ApiController]
[Route("api/equipos")]
[Tags("Inventario")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class RevisionController(
    VitaeDbContext db,
    IContextoUsuario contexto,
    TimeProvider reloj,
    LectorEquipos lector,
    RegistroServicios registroServicios) : ControllerBase
{
    private bool EsAdmin => User.IsInRole(ValoresRol.Admin);

    /// <summary>Confirma un equipo pendiente: pasa a activo y abre su primer servicio (RF-08). Solo admin.</summary>
    /// <remarks>
    /// Lo que busca el cliente es obligatorio: abre el primer servicio del equipo, en Ingreso. Si el cuerpo trae la
    /// identificación o la ficha, corrige esos datos y el evento "confirmacion" guarda la versión anterior. La ficha
    /// completa es obligatoria (RF-06): si el equipo no tiene una, hay que enviarla aquí. Lo mismo la identificación, si el
    /// cliente no encontró el serial. <c>queLePasa</c> del equipo es la propuesta de lo que busca el cliente.
    /// </remarks>
    /// <response code="200">Confirmado; devuelve el equipo actualizado.</response>
    /// <response code="400">Datos no válidos, o al equipo le falta la ficha o el serial y no se enviaron.</response>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">El equipo no está pendiente, o alguien lo revisó al mismo tiempo.</response>
    [HttpPost("{id:guid}/confirmacion")]
    [EnDemo(PermisoEnDemo.Registra)]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Confirmar(Guid id, ConfirmarEquipo datos, CancellationToken ct)
    {
        var equipo = await db.Equipos.Include(e => e.Ficha).SingleOrDefaultAsync(e => e.Id == id, ct);
        if (equipo is null)
        {
            return NoEncontrado();
        }

        if (equipo.Estado != EstadoEquipo.Pendiente)
        {
            return NoPendiente(equipo.Estado);
        }

        if (equipo.Version != datos.VersionEquipo)
        {
            return this.EquipoCambio();
        }

        if (equipo.Ficha is null && datos.Ficha is null)
        {
            ModelState.AddModelError(nameof(ConfirmarEquipo.Ficha),
                "El equipo no tiene ficha técnica. Envía la ficha completa en esta confirmación.");
        }

        if (equipo.Serial is null && equipo.CodigoInterno is null && datos.Identificacion is null)
        {
            ModelState.AddModelError(nameof(ConfirmarEquipo.Identificacion),
                "El equipo no tiene serial ni código interno. Envía la identificación completa en esta confirmación.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var antes = DatosEquipo.Instantanea(equipo);
        if (datos.Identificacion is { } identificacion)
        {
            DatosEquipo.AplicarIdentificacion(equipo, identificacion);
        }

        if (datos.Ficha is { } ficha)
        {
            if (equipo.Ficha is null)
            {
                equipo.Ficha = DatosEquipo.NuevaFicha(ficha);
            }
            else
            {
                DatosEquipo.AplicarFicha(equipo.Ficha, ficha);
            }
        }

        var despues = DatosEquipo.Instantanea(equipo);
        var ahora = reloj.GetUtcNow();
        equipo.Estado = EstadoEquipo.Activo;
        db.Eventos.Add(new EventoConfirmacion
        {
            EquipoId = equipo.Id,
            EmpresaId = equipo.EmpresaId,
            Fecha = ahora,
            AutorId = contexto.UsuarioId!.Value,
            RolAutor = Rol.Admin,
            VersionAnterior = antes == despues ? null : antes,
        });
        registroServicios.Abrir(equipo, datos.LoQueBuscaCliente, ahora);

        return await GuardarRevisionAsync(id, ct);
    }

    /// <summary>Rechaza un equipo pendiente, con motivo (RF-08). Solo admin.</summary>
    /// <remarks>El equipo queda "rechazado" y no se borra: conserva sus eventos.</remarks>
    /// <response code="200">Rechazado; devuelve el equipo.</response>
    /// <response code="400">Falta el motivo o no es válido.</response>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">El equipo no está pendiente, o alguien lo revisó al mismo tiempo.</response>
    [HttpPost("{id:guid}/rechazo")]
    [EnDemo(PermisoEnDemo.Registra)]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Rechazar(Guid id, DatosMotivo datos, CancellationToken ct)
    {
        var equipo = await db.Equipos.SingleOrDefaultAsync(e => e.Id == id, ct);
        if (equipo is null)
        {
            return NoEncontrado();
        }

        if (equipo.Estado != EstadoEquipo.Pendiente)
        {
            return NoPendiente(equipo.Estado);
        }

        if (equipo.Version != datos.VersionEquipo)
        {
            return this.EquipoCambio();
        }

        equipo.Estado = EstadoEquipo.Rechazado;
        db.Eventos.Add(new EventoRechazo
        {
            EquipoId = equipo.Id,
            EmpresaId = equipo.EmpresaId,
            Fecha = reloj.GetUtcNow(),
            AutorId = contexto.UsuarioId!.Value,
            RolAutor = Rol.Admin,
            Motivo = datos.Motivo.Trim(),
        });

        return await GuardarRevisionAsync(id, ct);
    }

    /// <summary>Da de baja un equipo, con motivo (RF-09). Admin y cliente.</summary>
    /// <remarks>
    /// El equipo no se borra (RNF-03): queda "de_baja" con todo su historial y se sigue pudiendo consultar.
    /// Un cliente solo puede dar de baja equipos de sus empresas. Se puede dar de baja un equipo pendiente o activo.
    /// Si tiene un servicio abierto, solo puede el técnico, que después lo termina en el equipo ya de baja.
    /// </remarks>
    /// <response code="200">Dado de baja; devuelve el equipo.</response>
    /// <response code="400">Falta el motivo o no es válido.</response>
    /// <response code="404">No existe o no es visible para el usuario.</response>
    /// <response code="409">El equipo ya está de baja o fue rechazado, o un cliente lo pide con un servicio abierto.</response>
    [HttpPost("{id:guid}/baja")]
    [EnDemo(PermisoEnDemo.Registra)]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DarDeBaja(Guid id, DatosMotivo datos, CancellationToken ct)
    {
        var equipo = await db.Equipos.SingleOrDefaultAsync(e => e.Id == id, ct);
        if (equipo is null)
        {
            return NoEncontrado();
        }

        if (equipo.Estado is not (EstadoEquipo.Pendiente or EstadoEquipo.Activo))
        {
            return Problem(title: "No se puede dar de baja",
                detail: $"El equipo está \"{ConvertidorEnumSnakeCase<EstadoEquipo>.ATexto(equipo.Estado)}\": solo se da de baja un equipo pendiente o activo.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (!EsAdmin && await registroServicios.TieneServicioAbiertoAsync(id, ct))
        {
            return Problem(title: "Servicio abierto",
                detail: "El técnico está trabajando en este equipo. Habla con él para terminar el servicio o para que lo dé de baja.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (equipo.Version != datos.VersionEquipo)
        {
            return this.EquipoCambio();
        }

        equipo.Estado = EstadoEquipo.DeBaja;
        db.Eventos.Add(new EventoBaja
        {
            EquipoId = equipo.Id,
            EmpresaId = equipo.EmpresaId,
            Fecha = reloj.GetUtcNow(),
            AutorId = contexto.UsuarioId!.Value,
            RolAutor = EsAdmin ? Rol.Admin : Rol.Cliente,
            Motivo = datos.Motivo.Trim(),
        });

        return await GuardarRevisionAsync(id, ct);
    }

    private async Task<IActionResult> GuardarRevisionAsync(Guid id, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return this.EquipoCambio();
        }

        return Ok(await lector.PorIdAsync(id, ct));
    }

    private ObjectResult NoEncontrado() =>
        Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese id o no tienes acceso a él.",
            statusCode: StatusCodes.Status404NotFound);

    private ObjectResult NoPendiente(EstadoEquipo estado) =>
        Problem(title: "El equipo no está pendiente",
            detail: $"Solo se revisa un equipo pendiente y este está \"{ConvertidorEnumSnakeCase<EstadoEquipo>.ATexto(estado)}\".",
            statusCode: StatusCodes.Status409Conflict);
}
