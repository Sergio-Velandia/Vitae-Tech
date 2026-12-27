using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Adjuntos;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Informes;

namespace VitaeTech.Api.Privacidad;

/// <summary>Borrado de datos personales (RF-21). Solo admin.</summary>
[ApiController]
[Route("api/supresiones")]
[Authorize(Policy = Politicas.SoloAdmin)]
[Tags("Privacidad")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class SupresionesController(
    VitaeDbContext db, ServicioSupresiones supresiones, IAlmacenAdjuntos almacen, IContextoUsuario contexto, TimeProvider reloj) : ControllerBase
{
    private const string MotivoRepiteElDato = "El motivo repite el dato que se borra, y quedaría guardado aquí. Escríbelo sin nombres, correos ni teléfonos.";

    /// <summary>Lista las solicitudes de borrado, primero las abiertas que vencen antes.</summary>
    [HttpGet]
    [ProducesResponseType<ListaPaginada<SupresionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar([FromQuery] Paginacion paginacion, CancellationToken ct) =>
        Ok(await db.Supresiones.AsNoTracking().OrderBy(s => s.AtendidaEn != null).ThenBy(s => s.AtendidaEn == null ? s.Limite : DateOnly.MaxValue)
            .ThenByDescending(s => s.AtendidaEn).ThenBy(s => s.Id).PaginarAsync(Proyectar, paginacion, ct));

    /// <summary>Una solicitud con la constancia de lo que se borró.</summary>
    /// <response code="404">No existe.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<SupresionDetalleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        var solicitud = await Proyectar(db.Supresiones.AsNoTracking().Where(s => s.Id == id)).SingleOrDefaultAsync(ct);
        if (solicitud is null)
        {
            return NoEncontrada();
        }

        var registros = await db.RegistrosSupresion.AsNoTracking().Where(r => r.SupresionId == id).OrderBy(r => r.Fecha).ThenBy(r => r.Id)
            .Select(r => new { r.Fecha, Autor = db.Usuarios.Where(u => u.Id == r.AutorId).Select(u => u.Nombre).First(), r.Tabla, r.Campo, r.RegistroId })
            .ToListAsync(ct);
        return Ok(new SupresionDetalleDto(solicitud, [.. registros.Select(r => new ConstanciaDto(r.Fecha, r.Autor, Lugar(r.Tabla, r.Campo), r.RegistroId))]));
    }

    /// <summary>Registra una solicitud. Sirve también para quien no tiene cuenta.</summary>
    /// <remarks>El límite son 15 días hábiles desde el día siguiente. No descuenta festivos, así que nunca da una fecha posterior a la legal.</remarks>
    /// <response code="201">Registrada.</response>
    /// <response code="400">Datos no válidos, fecha futura o un motivo que nombra a la persona.</response>
    /// <response code="409">La cuenta no es de un cliente o sus datos ya se borraron.</response>
    [HttpPost]
    [ProducesResponseType<SupresionDetalleDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Registrar(NuevaSupresion datos, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        if (datos.SolicitadaEn > DateOnly.FromDateTime(ahora.ToOffset(TextosPdf.DesfaseColombia).DateTime))
        {
            return Invalido(nameof(datos.SolicitadaEn), "Ese día todavía no llega. Escribe cuándo recibiste la solicitud.");
        }

        if (datos.UsuarioId is { } cuentaId)
        {
            var (cuenta, impedimento) = await CuentaBorrableAsync(cuentaId, ct);
            if (impedimento is not null)
            {
                return impedimento;
            }

            if (await supresiones.NombraALaCuentaAsync(datos.Motivo, cuenta!, ct))
            {
                return Invalido(nameof(datos.Motivo), MotivoRepiteElDato);
            }
        }

        var solicitada = datos.SolicitadaEn!.Value;
        var solicitud = new Supresion
        {
            UsuarioId = datos.UsuarioId,
            SolicitadaEn = solicitada,
            Limite = ServicioSupresiones.LimiteDesde(solicitada),
            Motivo = datos.Motivo.Trim(),
            RegistradaPor = contexto.UsuarioId!.Value,
            RegistradaEn = ahora,
        };
        db.Supresiones.Add(solicitud);
        await db.SaveChangesAsync(ct);
        var dto = await Proyectar(db.Supresiones.AsNoTracking().Where(s => s.Id == solicitud.Id)).SingleAsync(ct);
        return CreatedAtAction(nameof(Obtener), new { id = solicitud.Id }, new SupresionDetalleDto(dto, []));
    }

    /// <summary>Cambia el motivo de una solicitud abierta, por ejemplo si repetía el dato.</summary>
    /// <response code="204">Cambiado.</response>
    /// <response code="400">El motivo está vacío o nombra a la persona.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">Ya está cerrada.</response>
    [HttpPut("{id:guid}/motivo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CambiarMotivo(Guid id, CambiarMotivo datos, CancellationToken ct)
    {
        var (solicitud, impedimento) = await AbiertaAsync(id, ct);
        if (impedimento is not null)
        {
            return impedimento;
        }

        var cuenta = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == solicitud!.UsuarioId && u.DatosBorradosEn == null, ct);
        if (cuenta is not null && await supresiones.NombraALaCuentaAsync(datos.Motivo, cuenta, ct))
        {
            return Invalido(nameof(datos.Motivo), MotivoRepiteElDato);
        }

        solicitud!.Motivo = datos.Motivo.Trim();
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Busca un dato en todos los textos y en las cuentas de clientes.</summary>
    /// <remarks>
    /// No distingue mayúsculas ni tildes y busca palabras completas. No reconoce apodos ni mira dentro de las fotos y los archivos: eso lo
    /// revisa una persona. No cambia nada.
    /// </remarks>
    /// <response code="400">El texto es muy corto, o el motivo de la solicitud lo repite (error en <c>Motivo</c>).</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">Ya está cerrada.</response>
    [HttpPost("{id:guid}/buscar")]
    [ProducesResponseType<ResultadoBusqueda>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Buscar(Guid id, BuscarDatos datos, CancellationToken ct)
    {
        if (await RevisarFragmentoAsync(id, datos.Fragmento, ct) is { } impedimento)
        {
            return impedimento;
        }

        var coincidencias = await supresiones.BuscarAsync(datos.Fragmento, ct);
        return Ok(new ResultadoBusqueda(coincidencias, coincidencias.Count == ServicioSupresiones.MaximoCoincidencias,
            await supresiones.CuentasAsync(datos.Fragmento, ct)));
    }

    /// <summary>Tacha un dato en los registros elegidos. No se puede deshacer.</summary>
    /// <remarks>
    /// En su lugar queda "[dato personal borrado]"; el resto del texto, las fechas y los autores no cambian. O se tachan todos los elegidos, o
    /// ninguno. Queda constancia de quién, cuándo y dónde, nunca de qué.
    /// </remarks>
    /// <response code="204">Tachado.</response>
    /// <response code="400">Falta la confirmación, un campo no se puede tachar, o el motivo repite el dato.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">La solicitud está cerrada, o un registro cambió después de la búsqueda.</response>
    [HttpPost("{id:guid}/tachar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Tachar(Guid id, TacharDatos datos, CancellationToken ct)
    {
        if (!datos.Confirmo)
        {
            return FaltaConfirmar();
        }

        if (datos.Registros.Any(r => !CamposConTexto.Todos.Any(c => c.Tabla == r.Tabla && c.Columna == r.Campo)))
        {
            return Invalido(nameof(datos.Registros), "Uno de los registros no se puede tachar. Busca otra vez.");
        }

        if (await RevisarFragmentoAsync(id, datos.Fragmento, ct) is { } impedimento)
        {
            return impedimento;
        }

        return await supresiones.TacharAsync(id, contexto.UsuarioId!.Value, datos.Fragmento, datos.Registros, ct)
            ? NoContent()
            : Problem(title: "Algo cambió desde la búsqueda",
                detail: "Uno de los textos elegidos ya no tiene ese dato. No se borró nada: busca otra vez y vuelve a elegir.",
                statusCode: StatusCodes.Status409Conflict);
    }

    /// <summary>Los archivos de un equipo, también las fotos anteriores y los de otras empresas que lo tuvieron.</summary>
    /// <param name="id">Solicitud.</param>
    /// <param name="equipo" example="VT-7K3M9QPA">Código del equipo.</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="404">No existe la solicitud o el equipo.</response>
    [HttpGet("{id:guid}/archivos")]
    [ProducesResponseType<IReadOnlyList<ArchivoDeEquipoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Archivos(Guid id, [FromQuery] string equipo, CancellationToken ct)
    {
        if (!await db.Supresiones.AnyAsync(s => s.Id == id, ct))
        {
            return NoEncontrada();
        }

        var codigo = equipo.Trim().ToUpperInvariant();
        var encontrado = await db.Equipos.AsNoTracking().Where(e => e.CodigoQr == codigo)
            .Select(e => new { e.Id, Foto = e.Ficha == null ? null : e.Ficha.FotoAdjuntoId }).SingleOrDefaultAsync(ct);
        if (encontrado is null)
        {
            return Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese código.", statusCode: StatusCodes.Status404NotFound);
        }

        var huella = ServicioSupresiones.HuellaArchivoBorrado;
        return Ok(await db.Adjuntos.AsNoTracking().Where(a => a.EquipoId == encontrado.Id).OrderByDescending(a => a.CreadoEn).ThenBy(a => a.Id)
            .Select(a => new ArchivoDeEquipoDto(a.Id, a.TipoContenido, a.TamanoOriginal, a.CreadoEn,
                db.Empresas.Where(e => e.Id == a.EmpresaId).Select(e => e.Nombre).First(),
                db.Evidencias.Where(e => e.AdjuntoId == a.Id).Select(e => (long?)e.Servicio.NumeroOrden).FirstOrDefault(),
                db.Evidencias.Where(e => e.AdjuntoId == a.Id).Select(e => e.Descripcion).FirstOrDefault(),
                a.Id == encontrado.Foto, a.Sha256 == huella))
            .ToListAsync(ct));
    }

    /// <summary>Un archivo, para revisarlo.</summary>
    /// <response code="404">No existe.</response>
    [HttpGet("{id:guid}/archivos/{archivoId:guid}/contenido")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "image/jpeg", "image/png", "application/pdf", "text/plain")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Archivo(Guid id, Guid archivoId, CancellationToken ct) =>
        await almacen.LeerAsync(db.Adjuntos.Where(a => a.Id == archivoId && db.Supresiones.Any(s => s.Id == id)), ct) is { } archivo
            ? this.Entregar(archivo, $"archivo-{archivoId}")
            : ArchivoNoEncontrado();

    /// <summary>Borra un archivo completo y deja en su lugar una imagen que lo dice. No se puede deshacer.</summary>
    /// <response code="204">Borrado.</response>
    /// <response code="400">Falta la confirmación.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">La solicitud está cerrada.</response>
    [HttpPost("{id:guid}/archivos/{archivoId:guid}/borrar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> BorrarArchivo(Guid id, Guid archivoId, ConfirmarBorrado datos, CancellationToken ct)
    {
        if (!datos.Confirmo)
        {
            return FaltaConfirmar();
        }

        var (_, impedimento) = await AbiertaAsync(id, ct);
        if (impedimento is not null)
        {
            return impedimento;
        }

        if (!await db.Adjuntos.AnyAsync(a => a.Id == archivoId, ct))
        {
            return ArchivoNoEncontrado();
        }

        await supresiones.BorrarArchivoAsync(id, contexto.UsuarioId!.Value, archivoId, ct);
        return NoContent();
    }

    /// <summary>Borra los datos de una cuenta y la cierra. No se puede deshacer.</summary>
    /// <remarks>
    /// El nombre pasa a "Persona eliminada"; se borran el correo, la contraseña, las sesiones, los enlaces de invitación y las empresas. Sus
    /// registros en el historial siguen. La cuenta del técnico no se borra desde aquí.
    /// </remarks>
    /// <response code="204">Borrada.</response>
    /// <response code="400">Falta la confirmación, o el motivo nombra a la persona (error en <c>Motivo</c>).</response>
    /// <response code="404">No existe la solicitud o la cuenta.</response>
    /// <response code="409">Está cerrada, es de otra cuenta, o esa cuenta no se puede borrar.</response>
    [HttpPost("{id:guid}/cuenta")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> BorrarCuenta(Guid id, BorrarCuenta datos, CancellationToken ct)
    {
        if (!datos.Confirmo)
        {
            return FaltaConfirmar();
        }

        var (solicitud, impedimento) = await AbiertaAsync(id, ct);
        if (impedimento is not null)
        {
            return impedimento;
        }

        if (solicitud!.UsuarioId is { } otra && otra != datos.UsuarioId)
        {
            return Problem(title: "Es la solicitud de otra cuenta", detail: "Registra otra solicitud para esta cuenta.", statusCode: StatusCodes.Status409Conflict);
        }

        var (cuenta, rechazo) = await CuentaBorrableAsync(datos.UsuarioId, ct);
        if (rechazo is not null)
        {
            return rechazo;
        }

        if (await supresiones.NombraALaCuentaAsync(solicitud.Motivo, cuenta!, ct))
        {
            return Invalido(nameof(Supresion.Motivo), MotivoRepiteElDato);
        }

        await supresiones.BorrarCuentaAsync(id, contexto.UsuarioId!.Value, datos.UsuarioId, ct);
        return NoContent();
    }

    /// <summary>Cierra la solicitud: ya se borró lo que se pidió. Después no permite borrar nada más.</summary>
    /// <response code="204">Cerrada.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">Ya estaba cerrada.</response>
    [HttpPost("{id:guid}/cierre")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cerrar(Guid id, CancellationToken ct)
    {
        var (solicitud, impedimento) = await AbiertaAsync(id, ct);
        if (impedimento is not null)
        {
            return impedimento;
        }

        solicitud!.AtendidaEn = reloj.GetUtcNow();
        solicitud.AtendidaPor = contexto.UsuarioId;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private IQueryable<SupresionDto> Proyectar(IQueryable<Supresion> consulta) => consulta.Select(s => new SupresionDto(
        s.Id, s.UsuarioId, db.Usuarios.Where(u => u.Id == s.UsuarioId).Select(u => u.Nombre).FirstOrDefault(),
        db.Usuarios.Any(u => u.Id == s.UsuarioId && u.DatosBorradosEn != null), s.SolicitadaEn, s.Limite, s.Motivo, s.RegistradaEn, s.AtendidaEn,
        s.Registros.Count));

    private static string Lugar(string tabla, string campo) => (tabla, campo) switch
    {
        ("usuario", _) => "Cuenta",
        ("adjunto", _) => "Archivo",
        _ => CamposConTexto.Todos.FirstOrDefault(c => c.Tabla == tabla && c.Columna == campo)?.Nombre ?? $"{tabla}.{campo}",
    };

    private async Task<(Supresion? Solicitud, IActionResult? Impedimento)> AbiertaAsync(Guid id, CancellationToken ct)
    {
        var solicitud = await db.Supresiones.SingleOrDefaultAsync(s => s.Id == id, ct);
        return solicitud switch
        {
            null => (null, NoEncontrada()),
            { AtendidaEn: not null } => (null, Problem(title: "La solicitud está cerrada", detail: "Si hay que borrar algo más, registra otra solicitud.",
                statusCode: StatusCodes.Status409Conflict)),
            _ => (solicitud, null),
        };
    }

    /// <summary>Lo que impide buscar o tachar ese fragmento. Ningún mensaje lo repite.</summary>
    private async Task<IActionResult?> RevisarFragmentoAsync(Guid id, string fragmento, CancellationToken ct)
    {
        var (solicitud, impedimento) = await AbiertaAsync(id, ct);
        if (impedimento is not null)
        {
            return impedimento;
        }

        if (!await supresiones.SePuedeBuscarAsync(fragmento, ct))
        {
            return Invalido(nameof(BuscarDatos.Fragmento), "Escribe al menos 3 caracteres, con alguna letra o número.");
        }

        return await supresiones.ContieneAsync(solicitud!.Motivo, fragmento, ct) ? Invalido(nameof(Supresion.Motivo), MotivoRepiteElDato) : null;
    }

    private async Task<(Usuario? Cuenta, IActionResult? Impedimento)> CuentaBorrableAsync(Guid usuarioId, CancellationToken ct)
    {
        var cuenta = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == usuarioId, ct);
        return cuenta switch
        {
            null => (null, Problem(title: "Usuario no encontrado", detail: "No existe un usuario con ese id.", statusCode: StatusCodes.Status404NotFound)),
            { Rol: not Rol.Cliente } => (null, Problem(title: "Esta cuenta no se borra aquí",
                detail: "Es la cuenta del técnico, que responde por los datos y firma el historial.", statusCode: StatusCodes.Status409Conflict)),
            { DatosBorradosEn: not null } => (null, Problem(title: "Los datos ya se borraron", detail: "Esa cuenta ya no tiene datos personales.",
                statusCode: StatusCodes.Status409Conflict)),
            _ => (cuenta, null),
        };
    }

    private ActionResult FaltaConfirmar() => Invalido(nameof(ConfirmarBorrado.Confirmo), "Confirma que quieres borrarlo: no se puede deshacer.");

    private ActionResult Invalido(string campo, string mensaje)
    {
        ModelState.AddModelError(campo, mensaje);
        return ValidationProblem(ModelState);
    }

    private ObjectResult NoEncontrada() =>
        Problem(title: "Solicitud no encontrada", detail: "No existe una solicitud con ese id.", statusCode: StatusCodes.Status404NotFound);

    private ObjectResult ArchivoNoEncontrado() =>
        Problem(title: "Archivo no encontrado", detail: "No existe un archivo con ese id.", statusCode: StatusCodes.Status404NotFound);
}
