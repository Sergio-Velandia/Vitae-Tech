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
/// Inventario de equipos. Consultar: admin y clientes. Crear y editar: solo admin.
/// Ningún equipo se borra (RNF-03): no existe DELETE; el retiro es un evento de baja.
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
            Tipo = datos.Tipo!.Value,
            Marca = datos.Marca.Trim(),
            Modelo = datos.Modelo.Trim(),
            Serial = ValidacionEquipo.Opcional(datos.Serial),
            CodigoInterno = ValidacionEquipo.Opcional(datos.CodigoInterno),
            Estado = datos.Estado,
            RegistradoPor = contexto.UsuarioId!.Value,
            RegistradoEn = reloj.GetUtcNow(),
            Ficha = NuevaFicha(datos.Ficha!),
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

        equipo.Tipo = datos.Tipo!.Value;
        equipo.Marca = datos.Marca.Trim();
        equipo.Modelo = datos.Modelo.Trim();
        equipo.Serial = ValidacionEquipo.Opcional(datos.Serial);
        equipo.CodigoInterno = ValidacionEquipo.Opcional(datos.CodigoInterno);
        equipo.Estado = datos.Estado!.Value;
        await db.SaveChangesAsync(ct);
        return await Obtener(id, ct);
    }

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

    private static FichaTecnica NuevaFicha(DatosFicha d) =>
        new()
        {
            Procesador = d.Procesador.Trim(),
            RamGb = d.RamGb,
            AlmacenamientoTipo = d.AlmacenamientoTipo!.Value,
            AlmacenamientoGb = d.AlmacenamientoGb,
            SistemaOperativo = d.SistemaOperativo.Trim(),
            VersionSo = d.VersionSo.Trim(),
            UsoPrincipal = d.UsoPrincipal.Trim(),
            AsignadoA = d.AsignadoA.Trim(),
            FechaCompra = d.FechaCompra,
            GarantiaHasta = d.GarantiaHasta,
            PlacaBase = ValidacionEquipo.Opcional(d.PlacaBase),
            Grafica = ValidacionEquipo.Opcional(d.Grafica),
            Fuente = ValidacionEquipo.Opcional(d.Fuente),
            Red = ValidacionEquipo.Opcional(d.Red),
            Perifericos = ValidacionEquipo.Opcional(d.Perifericos),
            EstadoFisico = d.EstadoFisico,
            SoftwarePrincipal = ValidacionEquipo.Opcional(d.SoftwarePrincipal),
            Antivirus = ValidacionEquipo.Opcional(d.Antivirus),
            LicenciasAlDia = d.LicenciasAlDia,
            Ubicacion = ValidacionEquipo.Opcional(d.Ubicacion),
            HorarioUso = ValidacionEquipo.Opcional(d.HorarioUso),
        };

    /// <summary>"VT-" + 8 caracteres sin ambigüedad (sin 0/O ni 1/I).</summary>
    private static string GenerarCodigoQr() =>
        "VT-" + RandomNumberGenerator.GetString("23456789ABCDEFGHJKLMNPQRSTUVWXYZ", 8);

    private ObjectResult NoEncontrado() =>
        Problem(title: "Equipo no encontrado", detail: "No existe un equipo con ese id o no tienes acceso a él.",
            statusCode: StatusCodes.Status404NotFound);
}
