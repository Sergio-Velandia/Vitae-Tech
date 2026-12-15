using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Usuarios;

/// <summary>Gestión de usuarios. Solo admin.</summary>
[ApiController]
[Route("api/usuarios")]
[Authorize(Policy = Politicas.SoloAdmin)]
[Tags("Empresas y usuarios")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class UsuariosController(
    VitaeDbContext db,
    IPasswordHasher<Usuario> hasher,
    ServicioAutenticacion auth,
    IContextoUsuario contexto) : ControllerBase
{
    /// <summary>Lista todos los usuarios con sus empresas.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<UsuarioDto>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<UsuarioDto>> Listar(CancellationToken ct) =>
        await Proyectar(db.Usuarios.AsNoTracking().OrderBy(u => u.Nombre)).ToListAsync(ct);

    /// <summary>Obtiene un usuario por su id.</summary>
    /// <response code="404">No existe.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        var usuario = await Proyectar(db.Usuarios.AsNoTracking().Where(u => u.Id == id)).SingleOrDefaultAsync(ct);
        return usuario is null ? NoEncontrado() : Ok(usuario);
    }

    /// <summary>Crea un usuario (por defecto, cliente).</summary>
    /// <response code="201">Creado.</response>
    /// <response code="400">Datos no válidos.</response>
    /// <response code="409">Ya existe un usuario con ese correo.</response>
    [HttpPost]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Crear(CrearUsuario datos, CancellationToken ct)
    {
        var usuario = new Usuario
        {
            Nombre = datos.Nombre.Trim(),
            Correo = ServicioAutenticacion.NormalizarCorreo(datos.Correo),
            Rol = datos.Rol,
        };
        usuario.HashContrasena = hasher.HashPassword(usuario, datos.Contrasena);
        db.Usuarios.Add(usuario);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.EsViolacionUnica())
        {
            return CorreoDuplicado();
        }

        var dto = new UsuarioDto(usuario.Id, usuario.Nombre, usuario.Correo, usuario.Rol, usuario.Activo, usuario.DatosBorradosEn, []);
        return CreatedAtAction(nameof(Obtener), new { id = usuario.Id }, dto);
    }

    /// <summary>Actualiza nombre, correo, estado o contraseña de un usuario.</summary>
    /// <remarks>Desactivar o cambiar la contraseña revoca todas sus sesiones abiertas.</remarks>
    /// <response code="404">No existe.</response>
    /// <response code="409">Correo ya usado, o el admin intenta desactivarse a sí mismo.</response>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Actualizar(Guid id, ActualizarUsuario datos, CancellationToken ct)
    {
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null)
        {
            return NoEncontrado();
        }

        if (id == contexto.UsuarioId && datos.Activo == false)
        {
            return AutoDesactivacion();
        }

        var cerrarSesiones = (usuario.Activo && datos.Activo == false) || datos.NuevaContrasena is not null;
        usuario.Nombre = datos.Nombre.Trim();
        usuario.Correo = ServicioAutenticacion.NormalizarCorreo(datos.Correo);
        usuario.Activo = datos.Activo!.Value;
        if (datos.NuevaContrasena is not null)
        {
            usuario.HashContrasena = hasher.HashPassword(usuario, datos.NuevaContrasena);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.EsViolacionUnica())
        {
            return CorreoDuplicado();
        }

        if (cerrarSesiones)
        {
            await auth.RevocarTodosAsync(usuario.Id, "cambio_por_admin", ct);
        }

        return await Obtener(id, ct);
    }

    /// <summary>Desactiva un usuario y cierra sus sesiones.</summary>
    /// <remarks>No borra datos (el borrado de datos personales llega en una fase posterior).</remarks>
    /// <response code="204">Desactivado.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">El admin no puede desactivarse a sí mismo.</response>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Desactivar(Guid id, CancellationToken ct)
    {
        if (id == contexto.UsuarioId)
        {
            return AutoDesactivacion();
        }

        var filas = await db.Usuarios.Where(u => u.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Activo, false), ct);
        if (filas == 0)
        {
            return NoEncontrado();
        }

        await auth.RevocarTodosAsync(id, "usuario_desactivado", ct);
        return NoContent();
    }

    private static IQueryable<UsuarioDto> Proyectar(IQueryable<Usuario> consulta) =>
        consulta.Select(u => new UsuarioDto(
            u.Id, u.Nombre, u.Correo, u.Rol, u.Activo, u.DatosBorradosEn,
            u.Membresias.OrderBy(m => m.EmpresaId).Select(m => m.EmpresaId).ToList()));

    private ObjectResult NoEncontrado() =>
        Problem(title: "Usuario no encontrado", detail: "No existe un usuario con ese id.", statusCode: StatusCodes.Status404NotFound);

    private ObjectResult CorreoDuplicado() =>
        Problem(title: "Correo en uso", detail: "Ya existe un usuario con ese correo. Usa otro.", statusCode: StatusCodes.Status409Conflict);

    private ObjectResult AutoDesactivacion() =>
        Problem(title: "Acción no permitida", detail: "No puedes desactivar tu propia cuenta de admin.", statusCode: StatusCodes.Status409Conflict);
}
