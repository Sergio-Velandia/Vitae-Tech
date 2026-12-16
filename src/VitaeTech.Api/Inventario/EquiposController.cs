using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Usuarios;

namespace VitaeTech.Api.Inventario;

/// <summary>
/// Inventario de equipos y su ciclo de vida: alta, confirmación o rechazo, y baja. Cada paso queda como evento.
/// Ningún equipo se borra (RNF-03): no existe DELETE ni edición libre; el estado solo cambia con eventos.
/// Este controlador NO filtra por empresa: lo hace el filtro global del DbContext (componente Acceso).
/// </summary>
[ApiController]
[Route("api/equipos")]
[Tags("Inventario")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class EquiposController(
    VitaeDbContext db,
    IContextoUsuario contexto,
    TimeProvider reloj,
    IOptions<OpcionesInvitacion> opcionesApp) : ControllerBase
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    private bool EsAdmin => User.IsInRole(ValoresRol.Admin);

    private Rol RolActual => EsAdmin ? Rol.Admin : Rol.Cliente;

    /// <summary>Lista los equipos visibles para el usuario, por páginas.</summary>
    /// <remarks>
    /// El admin ve los equipos de todas las empresas. Un cliente ve solo los de las empresas activas
    /// donde tiene membresía. Con <c>empresaId</c> se filtra por una empresa (si el cliente no pertenece
    /// a ella, la lista sale vacía). Con <c>estado=pendiente</c>, el admin ve la cola de revisión.
    /// </remarks>
    /// <param name="empresaId">Opcional: solo los equipos de esta empresa.</param>
    /// <param name="estado">Opcional: "pendiente", "activo", "de_baja" o "rechazado".</param>
    /// <param name="paginacion">Página y tamaño (máximo 100).</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="400">Página o tamaño fuera de rango.</response>
    [HttpGet]
    [ProducesResponseType<ListaPaginada<EquipoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ListaPaginada<EquipoDto>> Listar([FromQuery] Guid? empresaId, [FromQuery] EstadoEquipo? estado,
        [FromQuery] Paginacion paginacion, CancellationToken ct)
    {
        var consulta = db.Equipos.AsNoTracking();
        if (empresaId is not null)
        {
            consulta = consulta.Where(e => e.EmpresaId == empresaId);
        }

        if (estado is not null)
        {
            consulta = consulta.Where(e => e.Estado == estado);
        }

        return await Proyectar(consulta.OrderBy(e => e.Empresa.Nombre).ThenBy(e => e.CodigoQr)).PaginarAsync(paginacion, ct);
    }

    /// <summary>Obtiene un equipo con su ficha técnica.</summary>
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

    /// <summary>Obtiene un equipo por su código VT, el que lleva el QR de la etiqueta.</summary>
    /// <remarks>
    /// El QR abre {UrlApp}/equipos/{código}; esa página llama a esta ruta. Pide sesión y respeta el rol: un cliente
    /// solo encuentra los equipos de sus empresas y para los demás recibe 404, igual que si el código no existiera.
    /// </remarks>
    /// <param name="codigo" example="VT-TREB0001">Código VT (no distingue mayúsculas).</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="404">No existe o no es visible para el usuario.</response>
    [HttpGet("codigo/{codigo}")]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ObtenerPorCodigo(string codigo, CancellationToken ct)
    {
        var normalizado = codigo.Trim().ToUpperInvariant();
        var equipo = await Proyectar(db.Equipos.AsNoTracking().Where(e => e.CodigoQr == normalizado)).SingleOrDefaultAsync(ct);
        return equipo is null ? NoEncontrado() : Ok(equipo);
    }

    /// <summary>Etiqueta de activo del equipo para imprimir (SVG de 60 × 30 mm).</summary>
    /// <remarks>
    /// Lleva solo el QR, el código VT y el serial (o el código interno). El QR abre la página del equipo en el
    /// frontend, que pide sesión. Solo se genera para equipos activos.
    /// </remarks>
    /// <response code="200">Imagen SVG.</response>
    /// <response code="404">No existe o no es visible para el usuario.</response>
    /// <response code="409">El equipo no está activo.</response>
    [HttpGet("{id:guid}/etiqueta")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, "image/svg+xml")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Etiqueta(Guid id, CancellationToken ct)
    {
        var equipo = await db.Equipos.AsNoTracking().Where(e => e.Id == id)
            .Select(e => new { e.CodigoQr, e.Serial, e.CodigoInterno, e.Estado })
            .SingleOrDefaultAsync(ct);
        if (equipo is null)
        {
            return NoEncontrado();
        }

        if (equipo.Estado != EstadoEquipo.Activo)
        {
            return Problem(title: "Equipo no activo",
                detail: $"Solo se imprime la etiqueta de un equipo activo y este está \"{ConvertidorEnumSnakeCase<EstadoEquipo>.ATexto(equipo.Estado)}\".",
                statusCode: StatusCodes.Status409Conflict);
        }

        var svg = EtiquetaActivo.Generar(opcionesApp.Value.UrlApp, equipo.CodigoQr, equipo.Serial, equipo.CodigoInterno);
        // Si alguien abre el SVG directo en el navegador, que no pueda ejecutar nada ni cargar recursos externos.
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; font-src data:";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(Encoding.UTF8.GetBytes(svg), "image/svg+xml");
    }

    /// <summary>Da de alta un equipo con su ficha técnica (RF-06 y RF-07).</summary>
    /// <remarks>
    /// Un cliente solo puede registrarlo en una de sus empresas y queda <b>pendiente</b> hasta que el admin lo revise.
    /// Si lo registra el admin, queda <b>activo</b>. En los dos casos se crea el evento "alta".
    /// El código VT lo genera el servidor; solo el admin puede proponer uno.
    /// </remarks>
    /// <response code="201">Registrado.</response>
    /// <response code="400">Datos no válidos (incluye textos que parecen claves o contraseñas).</response>
    /// <response code="404">La empresa no existe o el cliente no pertenece a ella.</response>
    /// <response code="409">Ya existe un equipo con ese código VT.</response>
    [HttpPost]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Crear(CrearEquipo datos, CancellationToken ct)
    {
        if (!EsAdmin && !string.IsNullOrWhiteSpace(datos.CodigoQr))
        {
            ModelState.AddModelError(nameof(datos.CodigoQr), "El código VT lo asigna el técnico. Deja este campo vacío.");
            return ValidationProblem(ModelState);
        }

        // El filtro global solo deja ver al cliente sus empresas activas: una ajena responde igual que una inexistente.
        if (!await db.Empresas.AnyAsync(e => e.Id == datos.EmpresaId, ct))
        {
            return Problem(title: "Empresa no encontrada",
                detail: "No existe una empresa con ese id o no perteneces a ella. Revisa tus empresas con GET /api/auth/me.",
                statusCode: StatusCodes.Status404NotFound);
        }

        var ahora = reloj.GetUtcNow();
        var equipo = new Equipo
        {
            EmpresaId = datos.EmpresaId!.Value,
            CodigoQr = string.IsNullOrWhiteSpace(datos.CodigoQr) ? GenerarCodigoQr() : datos.CodigoQr.Trim().ToUpperInvariant(),
            Tipo = datos.Tipo!.Value,
            Marca = datos.Marca.Trim(),
            Modelo = datos.Modelo.Trim(),
            Serial = ValidacionEquipo.Opcional(datos.Serial),
            CodigoInterno = ValidacionEquipo.Opcional(datos.CodigoInterno),
            Estado = EsAdmin ? EstadoEquipo.Activo : EstadoEquipo.Pendiente,
            RegistradoPor = contexto.UsuarioId!.Value,
            RegistradoEn = ahora,
            Ficha = NuevaFicha(datos.Ficha!),
        };
        equipo.Eventos.Add(new EventoAlta { Fecha = ahora, AutorId = equipo.RegistradoPor, RolAutor = RolActual });
        db.Equipos.Add(equipo);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.EsViolacionUnica())
        {
            return Problem(title: "Código VT en uso", detail: "Ya existe un equipo con ese código VT. Usa otro u omítelo para generarlo.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var dto = await Proyectar(db.Equipos.AsNoTracking().Where(e => e.Id == equipo.Id)).SingleAsync(ct);
        return CreatedAtAction(nameof(Obtener), new { id = equipo.Id }, dto);
    }

    /// <summary>Confirma un equipo pendiente: pasa a activo (RF-08). Solo admin.</summary>
    /// <remarks>
    /// El cuerpo es opcional. Si trae la identificación o la ficha, corrige esos datos y el evento "confirmacion"
    /// guarda la versión anterior. La ficha completa es obligatoria (RF-06): si el equipo no tiene una, hay que
    /// enviarla aquí.
    /// </remarks>
    /// <response code="200">Confirmado; devuelve el equipo actualizado.</response>
    /// <response code="400">Datos no válidos, o el equipo no tiene ficha y no se envió.</response>
    /// <response code="403">El usuario no es admin.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">El equipo no está pendiente, o alguien lo revisó al mismo tiempo.</response>
    [HttpPost("{id:guid}/confirmacion")]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Confirmar(Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ConfirmarEquipo? datos,
        CancellationToken ct)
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

        if (equipo.Ficha is null && datos?.Ficha is null)
        {
            ModelState.AddModelError(nameof(ConfirmarEquipo.Ficha),
                "El equipo no tiene ficha técnica. Envía la ficha completa en esta confirmación.");
            return ValidationProblem(ModelState);
        }

        var antes = Instantanea(equipo);
        if (datos?.Identificacion is { } identificacion)
        {
            equipo.Tipo = identificacion.Tipo!.Value;
            equipo.Marca = identificacion.Marca.Trim();
            equipo.Modelo = identificacion.Modelo.Trim();
            equipo.Serial = ValidacionEquipo.Opcional(identificacion.Serial);
            equipo.CodigoInterno = ValidacionEquipo.Opcional(identificacion.CodigoInterno);
        }

        if (datos?.Ficha is { } ficha)
        {
            if (equipo.Ficha is null)
            {
                equipo.Ficha = NuevaFicha(ficha);
            }
            else
            {
                AplicarFicha(equipo.Ficha, ficha);
            }
        }

        var despues = Instantanea(equipo);
        equipo.Estado = EstadoEquipo.Activo;
        db.Eventos.Add(new EventoConfirmacion
        {
            EquipoId = equipo.Id,
            Fecha = reloj.GetUtcNow(),
            AutorId = contexto.UsuarioId!.Value,
            RolAutor = Rol.Admin,
            VersionAnterior = antes == despues ? null : antes,
        });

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

        equipo.Estado = EstadoEquipo.Rechazado;
        db.Eventos.Add(new EventoRechazo
        {
            EquipoId = equipo.Id,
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
    /// </remarks>
    /// <response code="200">Dado de baja; devuelve el equipo.</response>
    /// <response code="400">Falta el motivo o no es válido.</response>
    /// <response code="404">No existe o no es visible para el usuario.</response>
    /// <response code="409">El equipo ya está de baja o fue rechazado.</response>
    [HttpPost("{id:guid}/baja")]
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

        equipo.Estado = EstadoEquipo.DeBaja;
        db.Eventos.Add(new EventoBaja
        {
            EquipoId = equipo.Id,
            Fecha = reloj.GetUtcNow(),
            AutorId = contexto.UsuarioId!.Value,
            RolAutor = RolActual,
            Motivo = datos.Motivo.Trim(),
        });

        return await GuardarRevisionAsync(id, ct);
    }

    /// <summary>Línea de vida del equipo: sus eventos en orden cronológico.</summary>
    /// <remarks>Los eventos siguen firmados con el nombre de su autor aunque hoy esté desactivado.</remarks>
    /// <response code="404">El equipo no existe o no es visible para el usuario.</response>
    [HttpGet("{id:guid}/eventos")]
    [ProducesResponseType<IReadOnlyList<EventoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Eventos(Guid id, CancellationToken ct)
    {
        if (!await db.Equipos.AnyAsync(e => e.Id == id, ct))
        {
            return NoEncontrado();
        }

        var filas = await db.Eventos.AsNoTracking()
            .Where(e => e.EquipoId == id)
            .OrderBy(e => e.Fecha).ThenBy(e => e.Id)
            .Select(e => new
            {
                e.Id,
                e.Tipo,
                e.Fecha,
                e.AutorId,
                AutorNombre = db.Usuarios.Where(u => u.Id == e.AutorId).Select(u => u.Nombre).Single(),
                e.RolAutor,
                Motivo = e is EventoBaja ? ((EventoBaja)e).Motivo : e is EventoRechazo ? ((EventoRechazo)e).Motivo : null,
                VersionAnterior = e is EventoConfirmacion ? ((EventoConfirmacion)e).VersionAnterior : null,
            })
            .ToListAsync(ct);

        return Ok(filas.Select(f => new EventoDto(f.Id, f.Tipo, f.Fecha, f.AutorId, f.AutorNombre, f.RolAutor, f.Motivo,
            f.VersionAnterior is null ? null : JsonDocument.Parse(f.VersionAnterior).RootElement.Clone())).ToList());
    }

    private async Task<IActionResult> GuardarRevisionAsync(Guid id, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problem(title: "El equipo cambió",
                detail: "Alguien modificó este equipo al mismo tiempo. Vuelve a cargarlo y revisa su estado.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return await Obtener(id, ct);
    }

    /// <summary>Datos corregibles del equipo como JSON, para compararlos y guardar la versión anterior.</summary>
    private static string Instantanea(Equipo e) => JsonSerializer.Serialize(new
    {
        identificacion = new { tipo = e.Tipo, marca = e.Marca, modelo = e.Modelo, serial = e.Serial, codigoInterno = e.CodigoInterno },
        ficha = e.Ficha is null ? null : AFichaDto(e.Ficha),
    }, _json);

    private static IQueryable<EquipoDto> Proyectar(IQueryable<Equipo> consulta) =>
        consulta.Select(e => new EquipoDto(
            e.Id, e.EmpresaId, e.Empresa.Nombre, e.CodigoQr, e.Tipo, e.Marca, e.Modelo,
            e.Serial, e.CodigoInterno, e.Estado, e.RegistradoPor, e.RegistradoEn,
            e.Ficha == null ? null : new FichaTecnicaDto(
                e.Ficha.Procesador, e.Ficha.RamGb, e.Ficha.AlmacenamientoTipo, e.Ficha.AlmacenamientoGb,
                e.Ficha.SistemaOperativo, e.Ficha.VersionSo, e.Ficha.UsoPrincipal, e.Ficha.AsignadoA,
                e.Ficha.FechaCompra, e.Ficha.GarantiaHasta, e.Ficha.PlacaBase, e.Ficha.Grafica, e.Ficha.Fuente,
                e.Ficha.Red, e.Ficha.Perifericos, e.Ficha.EstadoFisico, e.Ficha.SoftwarePrincipal, e.Ficha.Antivirus,
                e.Ficha.LicenciasAlDia, e.Ficha.Ubicacion, e.Ficha.HorarioUso)));

    private static FichaTecnicaDto AFichaDto(FichaTecnica f) => new(
        f.Procesador, f.RamGb, f.AlmacenamientoTipo, f.AlmacenamientoGb, f.SistemaOperativo, f.VersionSo, f.UsoPrincipal,
        f.AsignadoA, f.FechaCompra, f.GarantiaHasta, f.PlacaBase, f.Grafica, f.Fuente, f.Red, f.Perifericos, f.EstadoFisico,
        f.SoftwarePrincipal, f.Antivirus, f.LicenciasAlDia, f.Ubicacion, f.HorarioUso);

    private static FichaTecnica NuevaFicha(DatosFicha d)
    {
        var ficha = new FichaTecnica
        {
            Procesador = d.Procesador.Trim(),
            SistemaOperativo = d.SistemaOperativo.Trim(),
            VersionSo = d.VersionSo.Trim(),
            UsoPrincipal = d.UsoPrincipal.Trim(),
            AsignadoA = d.AsignadoA.Trim(),
        };
        AplicarFicha(ficha, d);
        return ficha;
    }

    private static void AplicarFicha(FichaTecnica f, DatosFicha d)
    {
        f.Procesador = d.Procesador.Trim();
        f.RamGb = d.RamGb;
        f.AlmacenamientoTipo = d.AlmacenamientoTipo!.Value;
        f.AlmacenamientoGb = d.AlmacenamientoGb;
        f.SistemaOperativo = d.SistemaOperativo.Trim();
        f.VersionSo = d.VersionSo.Trim();
        f.UsoPrincipal = d.UsoPrincipal.Trim();
        f.AsignadoA = d.AsignadoA.Trim();
        f.FechaCompra = d.FechaCompra;
        f.GarantiaHasta = d.GarantiaHasta;
        f.PlacaBase = ValidacionEquipo.Opcional(d.PlacaBase);
        f.Grafica = ValidacionEquipo.Opcional(d.Grafica);
        f.Fuente = ValidacionEquipo.Opcional(d.Fuente);
        f.Red = ValidacionEquipo.Opcional(d.Red);
        f.Perifericos = ValidacionEquipo.Opcional(d.Perifericos);
        f.EstadoFisico = d.EstadoFisico;
        f.SoftwarePrincipal = ValidacionEquipo.Opcional(d.SoftwarePrincipal);
        f.Antivirus = ValidacionEquipo.Opcional(d.Antivirus);
        f.LicenciasAlDia = d.LicenciasAlDia;
        f.Ubicacion = ValidacionEquipo.Opcional(d.Ubicacion);
        f.HorarioUso = ValidacionEquipo.Opcional(d.HorarioUso);
    }

    /// <summary>"VT-" + 8 caracteres sin ambigüedad (sin 0/O ni 1/I).</summary>
    private static string GenerarCodigoQr() =>
        "VT-" + RandomNumberGenerator.GetString("23456789ABCDEFGHJKLMNPQRSTUVWXYZ", 8);

    private ObjectResult NoEncontrado() =>
        Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese id o no tienes acceso a él.",
            statusCode: StatusCodes.Status404NotFound);

    private ObjectResult NoPendiente(EstadoEquipo estado) =>
        Problem(title: "El equipo no está pendiente",
            detail: $"Solo se revisa un equipo pendiente y este está \"{ConvertidorEnumSnakeCase<EstadoEquipo>.ATexto(estado)}\".",
            statusCode: StatusCodes.Status409Conflict);
}
