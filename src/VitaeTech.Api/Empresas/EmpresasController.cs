using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Empresas;

/// <summary>Gestión de empresas. Solo admin.</summary>
[ApiController]
[Route("api/empresas")]
[Authorize(Policy = Politicas.SoloAdmin)]
[Tags("Empresas y usuarios")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class EmpresasController(VitaeDbContext db) : ControllerBase
{
    /// <summary>Lista todas las empresas, activas e inactivas, por páginas.</summary>
    /// <response code="400">Página o tamaño fuera de rango.</response>
    [HttpGet]
    [ProducesResponseType<ListaPaginada<EmpresaDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ListaPaginada<EmpresaDto>> Listar([FromQuery] Paginacion paginacion, CancellationToken ct) =>
        await db.Empresas.AsNoTracking().OrderBy(e => e.Nombre).ThenBy(e => e.Id)
            .Select(e => new EmpresaDto(e.Id, e.Nombre, e.Tipo, e.Contacto, e.Activa, e.Version))
            .PaginarAsync(paginacion, ct);

    /// <summary>Obtiene una empresa por su id.</summary>
    /// <response code="404">No existe.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmpresaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        var empresa = await db.Empresas.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, ct);
        return empresa is null ? NoEncontrada() : Ok(EmpresaDto.Desde(empresa));
    }

    /// <summary>Crea una empresa.</summary>
    /// <response code="201">Creada.</response>
    /// <response code="400">Datos no válidos.</response>
    [HttpPost]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [ProducesResponseType<EmpresaDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Crear(CrearEmpresa datos, CancellationToken ct)
    {
        var empresa = new Empresa { Nombre = datos.Nombre.Trim(), Tipo = datos.Tipo!.Value, Contacto = datos.Contacto.Trim() };
        db.Empresas.Add(empresa);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Obtener), new { id = empresa.Id }, EmpresaDto.Desde(empresa));
    }

    /// <summary>Actualiza una empresa (incluido activarla o desactivarla).</summary>
    /// <response code="404">No existe.</response>
    /// <response code="409">Alguien la cambió después de que se cargó (<c>codigo: version_desactualizada</c>).</response>
    [HttpPut("{id:guid}")]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [ProducesResponseType<EmpresaDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Actualizar(Guid id, ActualizarEmpresa datos, CancellationToken ct)
    {
        var empresa = await db.Empresas.SingleOrDefaultAsync(e => e.Id == id, ct);
        if (empresa is null)
        {
            return NoEncontrada();
        }

        if (empresa.Version != datos.Version)
        {
            return EmpresaCambio();
        }

        empresa.Nombre = datos.Nombre.Trim();
        empresa.Tipo = datos.Tipo!.Value;
        empresa.Contacto = datos.Contacto.Trim();
        empresa.Activa = datos.Activa!.Value;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return EmpresaCambio();
        }

        return Ok(EmpresaDto.Desde(empresa));
    }

    /// <summary>Desactiva una empresa.</summary>
    /// <remarks>No borra datos: la empresa queda inactiva y sus clientes dejan de ver sus equipos.</remarks>
    /// <response code="204">Desactivada.</response>
    /// <response code="404">No existe.</response>
    [HttpDelete("{id:guid}")]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Desactivar(Guid id, CancellationToken ct)
    {
        var filas = await db.Empresas.Where(e => e.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Activa, false), ct);
        return filas == 0 ? NoEncontrada() : NoContent();
    }

    private ObjectResult EmpresaCambio() => this.CambioEntreTanto("La empresa cambió");

    private ObjectResult NoEncontrada() =>
        Problem(title: "Empresa no encontrada", detail: "No existe una empresa con ese id.", statusCode: StatusCodes.Status404NotFound);
}
