using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Inventario;

/// <summary>
/// Inventario de equipos. Consultar: admin y clientes. Crear, editar y borrar: solo admin.
/// Este controlador NO filtra por empresa: lo hace el filtro global del DbContext (componente Acceso).
/// </summary>
[ApiController]
[Route("api/equipos")]
[Tags("Inventario")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class EquiposController(VitaeDbContext db, IContextoUsuario contexto, TimeProvider reloj) : ControllerBase
{
    /// <summary>Lista los equipos visibles para el usuario.</summary>
    /// <remarks>
    /// El admin ve los equipos de todas las empresas. Un cliente ve solo los de las empresas activas
    /// donde tiene membresía. Con <c>empresaId</c> se filtra por una empresa; si el cliente no pertenece
    /// a ella, la lista sale vacía.
    /// </remarks>
    /// <param name="empresaId">Opcional: solo los equipos de esta empresa.</param>
    /// <param name="ct">Cancelación.</param>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EquipoDto>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<EquipoDto>> Listar([FromQuery] Guid? empresaId, CancellationToken ct)
    {
        var consulta = db.Equipos.AsNoTracking();
        if (empresaId is not null)
        {
            consulta = consulta.Where(e => e.EmpresaId == empresaId);
        }

        return await Proyectar(consulta.OrderBy(e => e.Empresa.Nombre).ThenBy(e => e.CodigoQr)).ToListAsync(ct);
    }

    /// <summary>Obtiene un equipo por su id.</summary>
    /// <remarks>Si el equipo es de una empresa a la que el cliente no pertenece, responde 404 (no revela que existe).</remarks>
    /// <response code="404">No existe o no es visible para el usuario.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        var equipo = await Proyectar(db.Equipos.AsNoTracking().Where(e => e.Id == id)).SingleOrDefaultAsync(ct);
        return equipo is null ? NoEncontrado() : Ok(equipo);
    }

    /// <summary>Registra un equipo. Solo admin.</summary>
    /// <response code="201">Registrado.</response>
    /// <response code="400">Datos no válidos o la empresa no existe.</response>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="409">Ya existe un equipo con ese código QR.</response>
    [HttpPost]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Crear(CrearEquipo datos, CancellationToken ct)
    {
        if (!await db.Empresas.AnyAsync(e => e.Id == datos.EmpresaId, ct))
        {
            ModelState.AddModelError(nameof(datos.EmpresaId), "La empresa no existe.");
            return ValidationProblem(ModelState);
        }

        var equipo = new Equipo
        {
            EmpresaId = datos.EmpresaId!.Value,
            CodigoQr = string.IsNullOrWhiteSpace(datos.CodigoQr) ? GenerarCodigoQr() : datos.CodigoQr.Trim().ToUpperInvariant(),
            Tipo = datos.Tipo.Trim(),
            Marca = datos.Marca.Trim(),
            Modelo = datos.Modelo.Trim(),
            Serial = datos.Serial.Trim(),
            Estado = datos.Estado,
            RegistradoPor = contexto.UsuarioId!.Value,
            RegistradoEn = reloj.GetUtcNow(),
        };
        db.Equipos.Add(equipo);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.EsViolacionUnica())
        {
            return Problem(title: "Código QR en uso", detail: "Ya existe un equipo con ese código QR. Usa otro u omítelo para generarlo.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var dto = await Proyectar(db.Equipos.AsNoTracking().Where(e => e.Id == equipo.Id)).SingleAsync(ct);
        return CreatedAtAction(nameof(Obtener), new { id = equipo.Id }, dto);
    }

    /// <summary>Actualiza los datos de un equipo. Solo admin.</summary>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="404">No existe.</response>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Actualizar(Guid id, ActualizarEquipo datos, CancellationToken ct)
    {
        var equipo = await db.Equipos.SingleOrDefaultAsync(e => e.Id == id, ct);
        if (equipo is null)
        {
            return NoEncontrado();
        }

        equipo.Tipo = datos.Tipo.Trim();
        equipo.Marca = datos.Marca.Trim();
        equipo.Modelo = datos.Modelo.Trim();
        equipo.Serial = datos.Serial.Trim();
        equipo.Estado = datos.Estado!.Value;
        await db.SaveChangesAsync(ct);
        return await Obtener(id, ct);
    }

    /// <summary>Borra un equipo. Solo admin.</summary>
    /// <remarks>Borrado definitivo: en esta fase aún no hay historial. Para retirarlo sin borrar, usa el estado "de_baja".</remarks>
    /// <response code="204">Borrado.</response>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="404">No existe.</response>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Borrar(Guid id, CancellationToken ct)
    {
        var filas = await db.Equipos.Where(e => e.Id == id).ExecuteDeleteAsync(ct);
        return filas == 0 ? NoEncontrado() : NoContent();
    }

    private static IQueryable<EquipoDto> Proyectar(IQueryable<Equipo> consulta) =>
        consulta.Select(e => new EquipoDto(
            e.Id, e.EmpresaId, e.Empresa.Nombre, e.CodigoQr, e.Tipo, e.Marca, e.Modelo,
            e.Serial, e.Estado, e.RegistradoPor, e.RegistradoEn));

    /// <summary>"VT-" + 8 caracteres sin ambigüedad (sin 0/O ni 1/I).</summary>
    private static string GenerarCodigoQr() =>
        "VT-" + RandomNumberGenerator.GetString("23456789ABCDEFGHJKLMNPQRSTUVWXYZ", 8);

    private ObjectResult NoEncontrado() =>
        Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese id o no tienes acceso a él.",
            statusCode: StatusCodes.Status404NotFound);
}
