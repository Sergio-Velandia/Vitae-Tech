using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Usuarios;

/// <summary>Membresías: qué clientes pertenecen a qué empresas. Solo admin.</summary>
[ApiController]
[Route("api/usuarios/{usuarioId:guid}/membresias")]
[Authorize(Policy = Politicas.SoloAdmin)]
[Tags("Empresas y usuarios")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class MembresiasController(VitaeDbContext db) : ControllerBase
{
    /// <summary>Lista las empresas a las que pertenece un cliente.</summary>
    /// <response code="404">El usuario no existe.</response>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EmpresaDelUsuario>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Listar(Guid usuarioId, CancellationToken ct)
    {
        if (!await db.Usuarios.AnyAsync(u => u.Id == usuarioId, ct))
        {
            return NoEncontrado("Usuario no encontrado");
        }

        var empresas = await db.Membresias.AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId)
            .OrderBy(m => m.Empresa.Nombre)
            .Select(m => new EmpresaDelUsuario(m.Empresa.Id, m.Empresa.Nombre, m.Empresa.Tipo))
            .ToListAsync(ct);
        return Ok(empresas);
    }

    /// <summary>Asigna un cliente a una empresa.</summary>
    /// <remarks>Idempotente: si la membresía ya existe, no cambia nada. El acceso es inmediato.</remarks>
    /// <response code="204">Asignado.</response>
    /// <response code="400">El usuario es admin (el admin no pertenece a empresas).</response>
    /// <response code="404">El usuario o la empresa no existen.</response>
    /// <response code="409">Los datos de esa cuenta se borraron.</response>
    [HttpPut("{empresaId:guid}")]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Asignar(Guid usuarioId, Guid empresaId, CancellationToken ct)
    {
        var usuario = await db.Usuarios.Where(u => u.Id == usuarioId).Select(u => new { u.Rol, u.DatosBorradosEn }).SingleOrDefaultAsync(ct);
        if (usuario is null)
        {
            return NoEncontrado("Usuario no encontrado");
        }

        if (usuario.DatosBorradosEn is not null)
        {
            return this.DatosBorrados();
        }

        if (usuario.Rol == Rol.Admin)
        {
            return Problem(title: "Membresía no válida", detail: "El admin ve todas las empresas y no necesita membresías.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!await db.Empresas.AnyAsync(e => e.Id == empresaId, ct))
        {
            return NoEncontrado("Empresa no encontrada");
        }

        if (!await db.Membresias.AnyAsync(m => m.UsuarioId == usuarioId && m.EmpresaId == empresaId, ct))
        {
            db.Membresias.Add(new Membresia { UsuarioId = usuarioId, EmpresaId = empresaId });
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.EsViolacionUnica())
            {
                // Otra petición la creó al mismo tiempo: el resultado es el mismo.
            }
        }

        return NoContent();
    }

    /// <summary>Quita a un cliente de una empresa.</summary>
    /// <remarks>El acceso se corta de inmediato: la siguiente petición del cliente ya no ve esos equipos.</remarks>
    /// <response code="204">Quitado.</response>
    /// <response code="404">La membresía no existe.</response>
    [HttpDelete("{empresaId:guid}")]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Quitar(Guid usuarioId, Guid empresaId, CancellationToken ct)
    {
        var filas = await db.Membresias
            .Where(m => m.UsuarioId == usuarioId && m.EmpresaId == empresaId)
            .ExecuteDeleteAsync(ct);
        return filas == 0 ? NoEncontrado("Membresía no encontrada") : NoContent();
    }

    private ObjectResult NoEncontrado(string titulo) =>
        Problem(title: titulo, detail: "Revisa los ids de usuario y empresa.", statusCode: StatusCodes.Status404NotFound);
}
