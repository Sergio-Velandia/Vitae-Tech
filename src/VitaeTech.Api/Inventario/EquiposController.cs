using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Historial;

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
    IOptions<OpcionesApp> opcionesApp,
    RegistroServicios registroServicios,
    LimitadorAltas limitadorAltas) : ControllerBase
{
    private bool EsAdmin => User.IsInRole(ValoresRol.Admin);

    private Rol RolActual => EsAdmin ? Rol.Admin : Rol.Cliente;

    /// <summary>Lista los equipos visibles para el usuario, por páginas.</summary>
    /// <remarks>
    /// El admin ve los equipos de todas las empresas. Un cliente ve solo los de las empresas activas
    /// donde tiene membresía. Con <c>empresaId</c> se filtra por una empresa (si el cliente no pertenece
    /// a ella, la lista sale vacía). Con <c>estado=pendiente</c>, el admin ve la cola de revisión.
    /// <para>
    /// <c>buscar</c> no distingue mayúsculas. Un cliente busca por una parte del código VT: "treb" encuentra VT-TREB0001.
    /// El admin busca además por serial, código interno, marca, modelo, empresa y "asignado a", sin distinguir tildes; si
    /// escribe varias palabras, el equipo debe tenerlas todas ("lenovo trebol").
    /// </para>
    /// <para>
    /// <c>atencion</c> filtra y ordena lo que pide atención, lo más antiguo primero: "en_curso" (servicio sin entregar) o
    /// "sin_servicio" (activos, sin servicio abierto y con más de seis meses desde la última entrega o, si nunca tuvieron
    /// servicio, desde el alta).
    /// </para>
    /// </remarks>
    /// <param name="empresaId">Opcional: solo los equipos de esta empresa.</param>
    /// <param name="estado">Opcional: "pendiente", "activo", "de_baja" o "rechazado".</param>
    /// <param name="atencion">Opcional: "en_curso" o "sin_servicio".</param>
    /// <param name="buscar" example="TREB">Opcional: texto a buscar, hasta 100 caracteres.</param>
    /// <param name="paginacion">Página y tamaño (máximo 100).</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="400">Página o tamaño fuera de rango.</response>
    [HttpGet]
    [ProducesResponseType<ListaPaginada<EquipoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ListaPaginada<EquipoDto>> Listar([FromQuery] Guid? empresaId, [FromQuery] EstadoEquipo? estado,
        [FromQuery] Atencion? atencion,
        [FromQuery, StringLength(100, ErrorMessage = "La búsqueda admite hasta 100 caracteres.")] string? buscar,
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

        // El filtro de empresa sigue en el DbContext: buscar no amplía lo visible.
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            consulta = EsAdmin ? BuscarEnTodo(consulta, buscar) : BuscarPorCodigo(consulta, buscar);
        }

        var ordenada = atencion switch
        {
            Atencion.EnCurso => EnCurso(consulta),
            Atencion.SinServicio => SinServicioDesde(consulta, reloj.GetUtcNow().AddMonths(-MesesSinServicio)),
            _ => consulta.OrderBy(e => e.Empresa.Nombre).ThenBy(e => e.CodigoQr),
        };
        var pagina = await ordenada.PaginarAsync(Proyectar, paginacion, ct);
        return pagina with { Elementos = await ConUltimoServicioAsync(pagina.Elementos, ct) };
    }

    /// <summary>Obtiene un equipo con su ficha técnica.</summary>
    /// <remarks>Si el equipo es de una empresa a la que el cliente no pertenece, responde 404 (no revela que existe).</remarks>
    /// <response code="404">No existe o no es visible para el usuario.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        var equipo = await BuscarUnoAsync(db.Equipos.AsNoTracking().Where(e => e.Id == id), ct);
        return equipo is null ? NoEncontrado() : Ok(equipo);
    }

    /// <summary>Obtiene un equipo por su código VT, el que lleva el QR de la etiqueta.</summary>
    /// <remarks>
    /// El QR abre {UrlFrontend}/equipos/{código}; esa página llama a esta ruta. Pide sesión y respeta el rol: un cliente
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
        var equipo = await BuscarUnoAsync(db.Equipos.AsNoTracking().Where(e => e.CodigoQr == normalizado), ct);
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

        var svg = EtiquetaActivo.Generar(opcionesApp.Value.UrlFrontend, equipo.CodigoQr, equipo.Serial, equipo.CodigoInterno);
        // Si alguien abre el SVG directo en el navegador, que no pueda ejecutar nada ni cargar recursos externos.
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; font-src data:";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(Encoding.UTF8.GetBytes(svg), "image/svg+xml");
    }

    /// <summary>Da de alta un equipo con su ficha técnica (RF-06 y RF-07).</summary>
    /// <remarks>
    /// Un cliente solo puede registrarlo en una de sus empresas y queda <b>pendiente</b> hasta que el admin lo revise.
    /// Envía solo tipo, marca, modelo, serial (si lo encuentra) y qué le pasa al equipo (<c>queLePasa</c>): la ficha
    /// técnica la completa el técnico al confirmar.
    /// Si lo registra el admin, va con la ficha completa y queda <b>activo</b>. En los dos casos se crea el evento "alta".
    /// El código VT lo genera el servidor; solo el admin puede proponer uno. El admin puede además abrir el primer
    /// servicio con lo que busca el cliente.
    /// </remarks>
    /// <response code="201">Registrado.</response>
    /// <response code="400">Datos no válidos (incluye textos que parecen claves o contraseñas).</response>
    /// <response code="404">La empresa no existe o el cliente no pertenece a ella.</response>
    /// <response code="409">Ya existe un equipo con ese código VT.</response>
    /// <response code="429">El cliente registró demasiados equipos en una hora. Espera lo que dice Retry-After.</response>
    [HttpPost]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Crear(CrearEquipo datos, CancellationToken ct)
    {
        foreach (var error in EsAdmin ? datos.ErroresDelAdmin() : datos.ErroresDelCliente())
        {
            foreach (var campo in error.MemberNames)
            {
                ModelState.AddModelError(campo, error.ErrorMessage!);
            }
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        // El filtro global solo deja ver al cliente sus empresas activas: una ajena responde igual que una inexistente.
        if (!await db.Empresas.AnyAsync(e => e.Id == datos.EmpresaId, ct))
        {
            return Problem(title: "Empresa no encontrada",
                detail: "No existe una empresa con ese id o no perteneces a ella. Revisa tus empresas con GET /api/auth/me.",
                statusCode: StatusCodes.Status404NotFound);
        }

        if (!EsAdmin)
        {
            using var cupo = limitadorAltas.Intentar(contexto.UsuarioId!.Value);
            if (!cupo.IsAcquired)
            {
                await limitadorAltas.ResponderRechazoAsync(HttpContext, cupo);
                return new EmptyResult();
            }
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
            Ficha = datos.Ficha is null ? null : DatosEquipo.NuevaFicha(datos.Ficha),
        };
        equipo.Eventos.Add(new EventoAlta
        {
            Fecha = ahora,
            AutorId = equipo.RegistradoPor,
            RolAutor = RolActual,
            QueLePasa = ValidacionEquipo.Opcional(datos.QueLePasa),
        });
        db.Equipos.Add(equipo);
        if (!string.IsNullOrWhiteSpace(datos.LoQueBuscaCliente))
        {
            registroServicios.Abrir(equipo.Id, datos.LoQueBuscaCliente, ahora);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.EsViolacionUnica())
        {
            return Problem(title: "Código VT en uso", detail: "Ya existe un equipo con ese código VT. Usa otro u omítelo para generarlo.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var dto = (await BuscarUnoAsync(db.Equipos.AsNoTracking().Where(e => e.Id == equipo.Id), ct))!;
        return CreatedAtAction(nameof(Obtener), new { id = equipo.Id }, dto);
    }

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
            Fecha = ahora,
            AutorId = contexto.UsuarioId!.Value,
            RolAutor = Rol.Admin,
            VersionAnterior = antes == despues ? null : antes,
        });
        registroServicios.Abrir(equipo.Id, datos.LoQueBuscaCliente, ahora);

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
    /// Si tiene un servicio abierto, solo puede el técnico, que después lo termina en el equipo ya de baja.
    /// </remarks>
    /// <response code="200">Dado de baja; devuelve el equipo.</response>
    /// <response code="400">Falta el motivo o no es válido.</response>
    /// <response code="404">No existe o no es visible para el usuario.</response>
    /// <response code="409">El equipo ya está de baja o fue rechazado, o un cliente lo pide con un servicio abierto.</response>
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

        if (!EsAdmin && await registroServicios.TieneServicioAbiertoAsync(id, ct))
        {
            return Problem(title: "Servicio abierto",
                detail: "El técnico está trabajando en este equipo. Habla con él para terminar el servicio o para que lo dé de baja.",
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

    /// <summary>RF-18: un equipo activo pide atención si pasa más de estos meses sin servicio.</summary>
    private const int MesesSinServicio = 6;

    // Los códigos se guardan en mayúsculas.
    private static IQueryable<Equipo> BuscarPorCodigo(IQueryable<Equipo> consulta, string buscar)
    {
        var fragmento = buscar.Trim().ToUpperInvariant();
        return consulta.Where(e => e.CodigoQr.Contains(fragmento));
    }

    /// <summary>
    /// Solo para el admin (RF-16). "Asignado a" es un dato personal: un cliente no puede tantear con él, ni en sus equipos.
    /// </summary>
    private static IQueryable<Equipo> BuscarEnTodo(IQueryable<Equipo> consulta, string buscar)
    {
        foreach (var palabra in buscar.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            // Los comodines de LIKE que escriba la persona se buscan como texto.
            var patron = $"%{palabra.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
            consulta = consulta.Where(e => EF.Functions.ILike(
                EF.Functions.Unaccent(e.CodigoQr + " " + e.Marca + " " + e.Modelo + " " + e.Empresa.Nombre + " "
                    + (e.Serial ?? "") + " " + (e.CodigoInterno ?? "") + " " + (e.Ficha!.AsignadoA ?? "")),
                EF.Functions.Unaccent(patron), "\\"));
        }

        return consulta;
    }

    private IQueryable<Equipo> EnCurso(IQueryable<Equipo> consulta) =>
        consulta
            .Join(db.ResumenesServicio.Where(r => r.Entrega == null), e => e.Id, r => r.EquipoId, (e, r) => new { Equipo = e, r.Ingreso })
            .OrderBy(f => f.Ingreso).ThenBy(f => f.Equipo.CodigoQr)
            .Select(f => f.Equipo);

    private IQueryable<Equipo> SinServicioDesde(IQueryable<Equipo> consulta, DateTimeOffset limite)
    {
        // Una sola agrupación para todos los equipos: preguntarlo por equipo es diez veces más lento.
        var porEquipo = db.ResumenesServicio.GroupBy(r => r.EquipoId)
            .Select(g => new { EquipoId = g.Key, Abiertos = g.Count(r => r.Entrega == null), Entrega = g.Max(r => r.Entrega) });
        return consulta
            .Where(e => e.Estado == EstadoEquipo.Activo)
            .LeftJoin(porEquipo, e => e.Id, s => s.EquipoId, (e, s) => new
            {
                Equipo = e,
                Abiertos = (int?)s!.Abiertos ?? 0,
                // La última entrega o, si nunca tuvo servicio, el alta.
                Desde = s!.Entrega ?? e.RegistradoEn,
            })
            .Where(f => f.Abiertos == 0 && f.Desde < limite)
            .OrderBy(f => f.Desde).ThenBy(f => f.Equipo.CodigoQr)
            .Select(f => f.Equipo);
    }

    /// <summary>
    /// Agrega a cada equipo su último servicio, con una sola consulta para todos. No va en <see cref="Proyectar"/> porque
    /// ahí PostgreSQL recorrería los servicios de todos los equipos, no solo los de la página.
    /// </summary>
    private async Task<IReadOnlyList<EquipoDto>> ConUltimoServicioAsync(IReadOnlyList<EquipoDto> equipos, CancellationToken ct)
    {
        var ids = equipos.Select(e => e.Id).ToList();
        var servicios = (await db.ResumenesServicio.AsNoTracking().Where(r => ids.Contains(r.EquipoId)).ToListAsync(ct))
            .ToLookup(r => r.EquipoId);
        return [.. equipos.Select(e => e with
        {
            // El abierto primero; si no hay, el de la última entrega.
            UltimoServicio = servicios[e.Id]
                .OrderByDescending(r => r.Entrega ?? DateTimeOffset.MaxValue).ThenByDescending(r => r.NumeroOrden)
                .Select(r => new UltimoServicioDto(r.ServicioId, r.NumeroOrden, r.Etapa, r.Entrega ?? r.Ingreso))
                .FirstOrDefault(),
        })];
    }

    private async Task<EquipoDto?> BuscarUnoAsync(IQueryable<Equipo> consulta, CancellationToken ct) =>
        await Proyectar(consulta).SingleOrDefaultAsync(ct) is { } equipo ? (await ConUltimoServicioAsync([equipo], ct))[0] : null;

    /// <summary>El equipo como lo ve la API. También lo usan los informes en PDF.</summary>
    internal static IQueryable<EquipoDto> Proyectar(IQueryable<Equipo> consulta) =>
        consulta.Select(e => new EquipoDto(
            e.Id, e.EmpresaId, e.Empresa.Nombre, e.CodigoQr, e.Tipo, e.Marca, e.Modelo,
            e.Serial, e.CodigoInterno, e.Estado, e.RegistradoPor, e.RegistradoEn,
            e.Ficha == null ? null : new FichaTecnicaDto(
                e.Ficha.Procesador, e.Ficha.RamGb, e.Ficha.AlmacenamientoTipo, e.Ficha.AlmacenamientoGb,
                e.Ficha.SistemaOperativo, e.Ficha.VersionSo, e.Ficha.UsoPrincipal, e.Ficha.AsignadoA,
                e.Ficha.FechaCompra, e.Ficha.GarantiaHasta, e.Ficha.PlacaBase, e.Ficha.Grafica, e.Ficha.Fuente,
                e.Ficha.Red, e.Ficha.Perifericos, e.Ficha.EstadoFisico, e.Ficha.SoftwarePrincipal, e.Ficha.Antivirus,
                e.Ficha.LicenciasAlDia, e.Ficha.Ubicacion, e.Ficha.HorarioUso),
            e.Ficha != null && e.Ficha.FotoAdjuntoId != null)
        {
            QueLePasa = e.Eventos.OfType<EventoAlta>().Select(a => a.QueLePasa).FirstOrDefault(),
            MotivoRechazo = e.Eventos.OfType<EventoRechazo>().Select(r => r.Motivo).FirstOrDefault(),
        });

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
