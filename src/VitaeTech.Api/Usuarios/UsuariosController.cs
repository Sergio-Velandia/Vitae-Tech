using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Privacidad;
using VitaeTech.Api.Validacion;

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
    ServicioAutorizaciones autorizaciones,
    IContextoUsuario contexto,
    IOptions<OpcionesInvitacion> opcionesInvitacion,
    IOptions<OpcionesApp> opcionesApp,
    TimeProvider reloj) : ControllerBase
{
    /// <summary>Lista todos los usuarios con sus empresas, por páginas.</summary>
    /// <response code="400">Página o tamaño fuera de rango.</response>
    [HttpGet]
    [ProducesResponseType<ListaPaginada<UsuarioDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ListaPaginada<UsuarioDto>> Listar([FromQuery] Paginacion paginacion, CancellationToken ct) =>
        await Proyectar(db.Usuarios.AsNoTracking().OrderBy(u => u.Nombre).ThenBy(u => u.Id)).PaginarAsync(paginacion, ct);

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
    /// <remarks>
    /// La contraseña es opcional. Sin ella, el usuario no puede entrar hasta que defina la suya con un enlace de
    /// invitación (POST /api/usuarios/{id}/invitacion). Para crear un cliente hay que declarar que la persona autorizó usar su
    /// nombre y su correo (<c>personaAutorizo</c>); al entrar, la persona lee el aviso y autoriza por su cuenta.
    /// </remarks>
    /// <response code="201">Creado.</response>
    /// <response code="400">Datos no válidos.</response>
    /// <response code="409">Ya existe un usuario con ese correo.</response>
    [HttpPost]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Crear(CrearUsuario datos, CancellationToken ct)
    {
        if (datos is { Rol: Rol.Cliente, PersonaAutorizo: false })
        {
            ModelState.AddModelError(nameof(datos.PersonaAutorizo), "Confirma que la persona te autorizó a usar su nombre y su correo. Si no, no crees la cuenta.");
            return ValidationProblem(ModelState);
        }

        var usuario = new Usuario
        {
            Nombre = datos.Nombre.Trim(),
            Correo = ServicioAutenticacion.NormalizarCorreo(datos.Correo),
            Rol = datos.Rol,
        };
        if (datos.Contrasena is not null)
        {
            if (PoliticaContrasena.Revisar(datos.Contrasena, usuario.Nombre, usuario.Correo) is { } falla)
            {
                ModelState.AddModelError(nameof(datos.Contrasena), falla);
                return ValidationProblem(ModelState);
            }

            usuario.HashContrasena = hasher.HashPassword(usuario, datos.Contrasena);
        }

        db.Usuarios.Add(usuario);
        if (usuario.Rol == Rol.Cliente)
        {
            // Con el usuario y en la misma transacción: no puede quedar una cuenta sin su constancia.
            usuario.Autorizaciones.Add(new Autorizacion
            {
                VersionAviso = (await autorizaciones.VigenteAsync(ct)).Version,
                Fecha = reloj.GetUtcNow(),
                Medio = MedioAutorizacion.DeclaradaPorTecnico,
            });
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.EsViolacionUnica())
        {
            return CorreoDuplicado();
        }

        var dto = new UsuarioDto(usuario.Id, usuario.Nombre, usuario.Correo, usuario.Rol, usuario.Activo, usuario.DatosBorradosEn, [],
            usuario.HashContrasena.Length > 0, [.. usuario.Autorizaciones.Select(a => new AutorizacionDto(a.VersionAviso, a.Fecha, a.Medio))],
            usuario.Version);
        return CreatedAtAction(nameof(Obtener), new { id = usuario.Id }, dto);
    }

    /// <summary>Genera un enlace de invitación para que el usuario defina su contraseña (RF-04).</summary>
    /// <remarks>
    /// Vitae Tech no envía correos: copia el enlace y compártelo con el usuario. Sirve una sola vez y vence a las 72
    /// horas (configurable). Generar uno nuevo anula los anteriores que no se hayan usado. También sirve para que
    /// alguien que olvidó su contraseña defina una nueva. Un cliente debe pertenecer al menos a una empresa activa.
    /// </remarks>
    /// <response code="200">Enlace generado. No se vuelve a mostrar.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">El usuario está inactivo, sus datos se borraron, o es un cliente sin empresas activas.</response>
    [HttpPost("{id:guid}/invitacion")]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [ProducesResponseType<InvitacionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Invitar(Guid id, CancellationToken ct)
    {
        var usuario = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null)
        {
            return NoEncontrado();
        }

        if (usuario.DatosBorradosEn is not null)
        {
            return this.DatosBorrados();
        }

        if (!usuario.PuedeIniciarSesion)
        {
            return Problem(title: "Usuario inactivo", detail: "El usuario está inactivo. Actívalo antes de invitarlo.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (usuario.Rol == Rol.Cliente && !await db.Membresias.AnyAsync(m => m.UsuarioId == id && m.Empresa.Activa, ct))
        {
            return Problem(title: "Cliente sin empresa",
                detail: "Asígnale al menos una empresa activa antes de invitarlo: sin empresa no vería ningún equipo.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var ahora = reloj.GetUtcNow();
        var opciones = opcionesInvitacion.Value;
        var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var invitacion = new Invitacion
        {
            UsuarioId = id,
            HashToken = ServicioTokens.Hashear(token),
            CreadaPor = contexto.UsuarioId!.Value,
            CreadaEn = ahora,
            ExpiraEn = ahora.AddHours(opciones.HorasVigencia),
        };

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await db.Invitaciones
            .Where(i => i.UsuarioId == id && i.UsadaEn == null && i.AnuladaEn == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.AnuladaEn, ahora), ct);
        db.Invitaciones.Add(invitacion);
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);

        return Ok(new InvitacionDto($"{opcionesApp.Value.UrlFrontend.TrimEnd('/')}/invitacion#token={token}", invitacion.ExpiraEn));
    }

    /// <summary>Actualiza nombre, correo, estado o contraseña de un usuario.</summary>
    /// <remarks>Desactivar o cambiar la contraseña revoca todas sus sesiones abiertas.</remarks>
    /// <response code="400">Datos no válidos, o una contraseña fácil de adivinar: dice por qué.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">Correo ya usado, datos borrados, el admin intenta desactivarse a sí mismo, o alguien cambió la cuenta después de que se cargó (<c>codigo: version_desactualizada</c>).</response>
    [HttpPut("{id:guid}")]
    [EnDemo(PermisoEnDemo.Bloqueada)]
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

        // Antes que la versión: un formulario viejo podría devolver el nombre de alguien ya borrado, y aquí no hay nada que comparar.
        if (usuario.DatosBorradosEn is not null)
        {
            return this.DatosBorrados();
        }

        if (usuario.Version != datos.Version)
        {
            return UsuarioCambio();
        }

        var cerrarSesiones = (usuario.Activo && datos.Activo == false) || datos.NuevaContrasena is not null;
        usuario.Nombre = datos.Nombre.Trim();
        usuario.Correo = ServicioAutenticacion.NormalizarCorreo(datos.Correo);
        usuario.Activo = datos.Activo!.Value;
        if (datos.NuevaContrasena is not null)
        {
            if (PoliticaContrasena.Revisar(datos.NuevaContrasena, usuario.Nombre, usuario.Correo) is { } falla)
            {
                ModelState.AddModelError(nameof(datos.NuevaContrasena), falla);
                return ValidationProblem(ModelState);
            }

            usuario.HashContrasena = hasher.HashPassword(usuario, datos.NuevaContrasena);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return UsuarioCambio();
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
    /// <remarks>No borra datos (para eso están las solicitudes de borrado, en /api/supresiones).</remarks>
    /// <response code="204">Desactivado.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">El admin no puede desactivarse a sí mismo, o los datos de la cuenta se borraron.</response>
    [HttpDelete("{id:guid}")]
    [EnDemo(PermisoEnDemo.Bloqueada)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Desactivar(Guid id, CancellationToken ct)
    {
        if (id == contexto.UsuarioId)
        {
            return AutoDesactivacion();
        }

        if (await db.Usuarios.AnyAsync(u => u.Id == id && u.DatosBorradosEn != null, ct))
        {
            return this.DatosBorrados();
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
            u.Membresias.OrderBy(m => m.EmpresaId).Select(m => m.EmpresaId).ToList(),
            u.HashContrasena != "",
            u.Autorizaciones.OrderByDescending(a => a.Fecha).Select(a => new AutorizacionDto(a.VersionAviso, a.Fecha, a.Medio)).ToList(),
            u.Version));

    private ObjectResult NoEncontrado() =>
        Problem(title: "Usuario no encontrado", detail: "No existe un usuario con ese id.", statusCode: StatusCodes.Status404NotFound);

    private ObjectResult UsuarioCambio() => this.CambioEntreTanto("La cuenta cambió");

    private ObjectResult CorreoDuplicado() =>
        Problem(title: "Correo en uso", detail: "Ya existe un usuario con ese correo. Usa otro.", statusCode: StatusCodes.Status409Conflict);

    private ObjectResult AutoDesactivacion() =>
        Problem(title: "Acción no permitida", detail: "No puedes desactivar tu propia cuenta de admin.", statusCode: StatusCodes.Status409Conflict);
}
