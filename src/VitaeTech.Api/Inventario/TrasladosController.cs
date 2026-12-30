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
/// Traslado de un equipo a otra empresa (RF-20). Solo admin. Quién ve qué después lo deciden los filtros globales de
/// <see cref="VitaeDbContext"/>: cada registro sigue siendo de la empresa que tenía el equipo cuando pasó.
/// </summary>
[ApiController]
[Route("api/equipos/{equipoId:guid}/traslados")]
[Authorize(Policy = Politicas.SoloAdmin)]
[Tags("Inventario")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class TrasladosController(
    VitaeDbContext db,
    IContextoUsuario contexto,
    TimeProvider reloj,
    LectorTraslados lector,
    RegistroServicios registroServicios) : ControllerBase
{
    /// <summary>Los traslados de un equipo, con su origen, su destino y su motivo. Solo admin.</summary>
    /// <response code="200">Del más reciente al más antiguo.</response>
    /// <response code="404">El equipo no existe.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<TrasladoReservadoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Listar(Guid equipoId, CancellationToken ct) =>
        await db.Equipos.AnyAsync(e => e.Id == equipoId, ct) ? Ok(await lector.DelEquipoAsync(equipoId, ct)) : NoEncontrado();

    /// <summary>Los componentes que se cambiaron en el equipo, para proponerlos en el diagnóstico del traslado. Solo admin.</summary>
    /// <remarks>
    /// Trae el tipo y la fecha, nunca un texto escrito por alguien: lo que se proponga lo leerá la empresa nueva. El técnico lo
    /// revisa, lo edita o lo quita antes de guardar.
    /// </remarks>
    /// <response code="200">Del más reciente al más antiguo.</response>
    /// <response code="404">El equipo no existe.</response>
    [HttpGet("componentes-cambiados")]
    [ProducesResponseType<IReadOnlyList<ComponenteCambiadoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ComponentesCambiados(Guid equipoId, CancellationToken ct) =>
        await db.Equipos.AnyAsync(e => e.Id == equipoId, ct) ? Ok(await lector.ComponentesCambiadosAsync(equipoId, ct)) : NoEncontrado();

    /// <summary>Traslada un equipo activo a otra empresa (RF-20). Solo admin.</summary>
    /// <remarks>
    /// La empresa nueva ve el diagnóstico, la ficha con la que llega y lo que pase después. La anterior deja de ver el equipo;
    /// sus registros se conservan y se le entrega el PDF de <c>GET /api/traslados/{id}/historial.pdf</c>. La foto y el código
    /// interno no pasan. El código VT no cambia: la etiqueta pegada en el equipo sigue sirviendo.
    /// </remarks>
    /// <response code="201">Trasladado; devuelve el traslado.</response>
    /// <response code="400">Datos no válidos, la empresa es la misma, o el equipo no tiene serial y falta el código interno.</response>
    /// <response code="404">El equipo o la empresa no existe.</response>
    /// <response code="409">El equipo no está activo, tiene un servicio abierto o cambió entre tanto, o la empresa está inactiva.</response>
    [HttpPost]
    [EnDemo(PermisoEnDemo.Registra)]
    [ProducesResponseType<TrasladoReservadoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Trasladar(Guid equipoId, NuevoTraslado datos, CancellationToken ct)
    {
        var equipo = await db.Equipos.Include(e => e.Ficha).SingleOrDefaultAsync(e => e.Id == equipoId, ct);
        if (equipo is null)
        {
            return NoEncontrado();
        }

        if (equipo.Estado != EstadoEquipo.Activo)
        {
            return Problem(title: "Equipo no activo",
                detail: $"Solo se traslada un equipo activo y este está \"{ConvertidorEnumSnakeCase<EstadoEquipo>.ATexto(equipo.Estado)}\".",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (equipo.Version != datos.VersionEquipo)
        {
            return this.EquipoCambio();
        }

        if (await registroServicios.TieneServicioAbiertoAsync(equipoId, ct))
        {
            return Problem(title: "Servicio abierto",
                detail: "Este equipo tiene un servicio sin entregar. Registra la entrega y después trasládalo.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var codigoInterno = ValidacionEquipo.Opcional(datos.CodigoInterno);
        if (datos.EmpresaId == equipo.EmpresaId)
        {
            ModelState.AddModelError(nameof(NuevoTraslado.EmpresaId), "El equipo ya es de esa empresa. Elige otra.");
        }

        if (equipo.Serial is null && codigoInterno is null)
        {
            ModelState.AddModelError(nameof(NuevoTraslado.CodigoInterno),
                "Este equipo no tiene serial: escribe el código interno que tendrá en la empresa nueva.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var destino = await db.Empresas.AsNoTracking().SingleOrDefaultAsync(e => e.Id == datos.EmpresaId, ct);
        if (destino is null)
        {
            return Problem(title: "Empresa no encontrada", detail: "No existe una empresa con ese id.", statusCode: StatusCodes.Status404NotFound);
        }

        if (!destino.Activa)
        {
            return Problem(title: "Empresa inactiva", detail: "Esa empresa está inactiva. Actívala o elige otra.",
                statusCode: StatusCodes.Status409Conflict);
        }

        // Todo en un solo guardado: o queda completo o no queda nada.
        var evento = new EventoTraslado
        {
            EquipoId = equipo.Id,
            EmpresaId = destino.Id,
            Fecha = reloj.GetUtcNow(),
            AutorId = contexto.UsuarioId!.Value,
            RolAutor = Rol.Admin,
            Traslado = new Traslado { Diagnostico = datos.Diagnostico.Trim() },
        };
        db.Eventos.Add(evento);
        db.TrasladosReservados.Add(new TrasladoReservado
        {
            EventoId = evento.Id,
            EmpresaOrigenId = equipo.EmpresaId,
            EmpresaDestinoId = destino.Id,
            Motivo = datos.Motivo.Trim(),
            DatosAnteriores = DatosEquipo.Instantanea(equipo),
        });

        equipo.EmpresaId = destino.Id;
        equipo.CodigoInterno = codigoInterno;
        // La ficha llega completa del formulario: lo que no se volvió a escribir queda vacío, no con el dato de la anterior.
        if (equipo.Ficha is null)
        {
            equipo.Ficha = DatosEquipo.NuevaFicha(datos.Ficha!);
        }
        else
        {
            DatosEquipo.AplicarFicha(equipo.Ficha, datos.Ficha!);
            // La foto puede mostrar la oficina o a alguien. El archivo se conserva con los registros de la empresa anterior.
            equipo.Ficha.FotoAdjuntoId = null;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Alguien abrió un servicio o cambió el equipo a la vez: gana uno.
            return this.EquipoCambio();
        }

        var dto = (await lector.DelEquipoAsync(equipoId, ct)).Single(t => t.Id == evento.Id);
        return CreatedAtAction(nameof(Listar), new { equipoId }, dto);
    }

    private ObjectResult NoEncontrado() =>
        Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese id o no tienes acceso a él.",
            statusCode: StatusCodes.Status404NotFound);
}
