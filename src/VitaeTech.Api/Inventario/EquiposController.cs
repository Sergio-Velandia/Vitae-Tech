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
using VitaeTech.Api.Demo;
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
    LimitadorAltas limitadorAltas,
    LectorEquipos lector) : ControllerBase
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
        var pagina = await ordenada.PaginarAsync(LectorEquipos.Proyectar, paginacion, ct);
        return pagina with { Elementos = await lector.ConUltimoServicioAsync(pagina.Elementos, ct) };
    }

    /// <summary>Obtiene un equipo con su ficha técnica.</summary>
    /// <remarks>Si el equipo es de una empresa a la que el cliente no pertenece, responde 404 (no revela que existe).</remarks>
    /// <response code="404">No existe o no es visible para el usuario.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EquipoDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct)
    {
        var equipo = await lector.PorIdAsync(id, ct);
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
        var equipo = await lector.BuscarUnoAsync(db.Equipos.AsNoTracking().Where(e => e.CodigoQr == normalizado), ct);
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
    [EnDemo(PermisoEnDemo.Registra)]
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
            EmpresaId = equipo.EmpresaId,
            Fecha = ahora,
            AutorId = equipo.RegistradoPor,
            RolAutor = RolActual,
            QueLePasa = ValidacionEquipo.Opcional(datos.QueLePasa),
        });
        db.Equipos.Add(equipo);
        if (!string.IsNullOrWhiteSpace(datos.LoQueBuscaCliente))
        {
            registroServicios.Abrir(equipo, datos.LoQueBuscaCliente, ahora);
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

        var dto = (await lector.PorIdAsync(equipo.Id, ct))!;
        return CreatedAtAction(nameof(Obtener), new { id = equipo.Id }, dto);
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
                // La última entrega o, si nunca tuvo servicio, desde que es de la empresa: con el alta, un equipo recién trasladado
                // saldría aquí y le diría a su empresa que es más viejo.
                Desde = s!.Entrega ?? e.Eventos.OfType<EventoTraslado>().Max(t => (DateTimeOffset?)t.Fecha) ?? e.RegistradoEn,
            })
            .Where(f => f.Abiertos == 0 && f.Desde < limite)
            .OrderBy(f => f.Desde).ThenBy(f => f.Equipo.CodigoQr)
            .Select(f => f.Equipo);
    }

    /// <summary>"VT-" + 8 caracteres sin ambigüedad (sin 0/O ni 1/I).</summary>
    private static string GenerarCodigoQr() =>
        "VT-" + RandomNumberGenerator.GetString("23456789ABCDEFGHJKLMNPQRSTUVWXYZ", 8);

    private ObjectResult NoEncontrado() =>
        Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese id o no tienes acceso a él.",
            statusCode: StatusCodes.Status404NotFound);
}
