using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Dominio;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Validacion;

namespace VitaeTech.Api.Historial;

/// <summary>
/// Correcciones (RF-13). Nada del historial se edita: corregir crea un evento "correccion" con el motivo, la versión
/// anterior y la nueva de los campos que cambian. Los datos del equipo y su ficha sí cambian en su fila, y la corrección
/// guarda cómo estaban. "Asignado a" nunca entra en las versiones: su cambio va en una tabla aparte (Ley 1581).
/// </summary>
[ApiController]
[Route("api")]
[Tags("Historial")]
[Authorize(Policy = Politicas.SoloAdmin)]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class CorreccionesController(VitaeDbContext db, LectorHistorial lector, IContextoUsuario contexto, TimeProvider reloj)
    : ControllerBase
{
    /// <summary>Corrige una etapa de un servicio, un cambio de componente o los datos del equipo (RF-13). Solo admin.</summary>
    /// <remarks>
    /// Se envía una sola de las tres partes, con el contenido completo como debe quedar, y el motivo. La corrección
    /// guarda solo los campos que cambian: su versión anterior y la nueva. El historial muestra la versión vigente marcada
    /// como corregida, y el cliente ve el motivo y la versión anterior. Un equipo pendiente se corrige al confirmarlo.
    /// </remarks>
    /// <param name="equipoId">Equipo.</param>
    /// <param name="datos">Qué se corrige y por qué.</param>
    /// <param name="ct">Cancelación.</param>
    /// <response code="201">Corregido; devuelve el evento de la corrección.</response>
    /// <response code="400">Datos no válidos, o la corrección no cambia nada.</response>
    /// <response code="404">El equipo no existe, o el servicio o el cambio no son de este equipo.</response>
    /// <response code="409">El equipo está pendiente o rechazado, la etapa no se ha registrado, o alguien cambió el equipo después de que se cargó (<c>codigo: version_desactualizada</c>).</response>
    [HttpPost("equipos/{equipoId:guid}/correcciones")]
    [EnDemo(PermisoEnDemo.Registra)]
    [ProducesResponseType<EventoHistorialDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Corregir(Guid equipoId, NuevaCorreccion datos, CancellationToken ct)
    {
        var equipo = await db.Equipos.Include(e => e.Ficha).SingleOrDefaultAsync(e => e.Id == equipoId, ct);
        if (equipo is null)
        {
            return NoEncontrado("Equipo no encontrado", "No existe un equipo con ese id.");
        }

        if (equipo.Estado is EstadoEquipo.Pendiente or EstadoEquipo.Rechazado)
        {
            return Problem(title: "Equipo sin confirmar",
                detail: equipo.Estado == EstadoEquipo.Pendiente
                    ? "Un equipo pendiente se corrige al confirmarlo: envía la identificación o la ficha en la confirmación."
                    : "Un equipo rechazado no se corrige.",
                statusCode: StatusCodes.Status409Conflict);
        }

        if (equipo.Version != datos.VersionEquipo)
        {
            return this.EquipoCambio();
        }

        var resultado = datos switch
        {
            { Etapa: { } etapa } => await CorregirEtapaAsync(equipoId, etapa, ct),
            { Cambio: { } cambio } => await CorregirCambioAsync(equipoId, cambio, ct),
            _ => CorregirEquipo(equipo, datos.Equipo!),
        };
        if (resultado.Error is { } error)
        {
            return error;
        }

        if (resultado.Anterior.Count == 0 && resultado.DatosPersonales.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "La corrección no cambia nada: el contenido enviado es igual al vigente.");
            return ValidationProblem(ModelState);
        }

        var evento = new EventoCorreccion
        {
            EquipoId = equipoId,
            // Corregir un registro de antes de un traslado no lo pasa a la empresa nueva.
            EmpresaId = resultado.EventoCorregidoId is { } corregido
                ? await db.Eventos.Where(e => e.Id == corregido).Select(e => e.EmpresaId).SingleAsync(ct)
                : equipo.EmpresaId,
            Fecha = reloj.GetUtcNow(),
            AutorId = contexto.UsuarioId!.Value,
            RolAutor = Rol.Admin,
            Correccion = new Correccion
            {
                Objetivo = resultado.Objetivo,
                EventoCorregidoId = resultado.EventoCorregidoId,
                Motivo = datos.Motivo.Trim(),
                VersionAnterior = resultado.Anterior.ToJsonString(DatosEquipo.Json),
                VersionNueva = resultado.Nueva.ToJsonString(DatosEquipo.Json),
            },
        };
        foreach (var dato in resultado.DatosPersonales)
        {
            evento.Correccion.DatosPersonales.Add(dato);
        }

        db.Eventos.Add(evento);
        // Toda corrección pasa por el control de concurrencia del equipo (xmin): si dos corrigen a la vez, la segunda
        // recibe 409 en lugar de guardar una versión anterior que ya no es la vigente.
        db.Entry(equipo).Property(e => e.Estado).IsModified = true;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return this.EquipoCambio();
        }

        return Created($"/api/equipos/{equipoId}/historial", await lector.EventoAsync(evento.Id, ct));
    }

    private async Task<Resultado> CorregirEtapaAsync(Guid equipoId, CorreccionEtapa datos, CancellationToken ct)
    {
        var servicio = await lector.ServicioAsync(datos.ServicioId!.Value, ct);
        if (servicio is null || servicio.EquipoId != equipoId)
        {
            return Resultado.Fallo(NoEncontrado("Servicio no encontrado", "Este equipo no tiene un servicio con ese id."));
        }

        var etapa = datos.Etapa!.Value;
        var vigente = servicio.Etapas.SingleOrDefault(e => e.Etapa == etapa);
        var nombre = ConvertidorEnumSnakeCase<Etapa>.ATexto(etapa);
        if (vigente is null)
        {
            return Resultado.Fallo(Problem(title: "Etapa sin registrar",
                detail: $"El servicio aún no tiene la etapa \"{nombre}\": no hay nada que corregir ahí.",
                statusCode: StatusCodes.Status409Conflict));
        }

        // Los campos de esa etapa, como están y como deben quedar.
        var campos = etapa switch
        {
            Etapa.Ingreso => new (string Clave, string? Actual, string? Pedido)[] { (VersionVigente.LoQueBuscaCliente, servicio.LoQueBuscaCliente, datos.LoQueBuscaCliente) },
            Etapa.Diagnostico =>
            [
                (VersionVigente.Diagnostico, vigente.Diagnostico, datos.Diagnostico),
                (VersionVigente.SolucionPropuesta, vigente.SolucionPropuesta, datos.SolucionPropuesta),
            ],
            Etapa.Tratamiento =>
            [
                (VersionVigente.LoQueSeHizo, vigente.LoQueSeHizo, datos.LoQueSeHizo),
                (VersionVigente.Motivo, vigente.Motivo, datos.Motivo),
            ],
            _ => [],
        };
        var (anterior, nueva) = Diferencias([.. campos, (VersionVigente.Observacion, vigente.Observacion, datos.Observacion)]);
        if (datos.Fecha is { } pedida)
        {
            // PostgreSQL guarda microsegundos: se compara y se guarda con esa misma precisión.
            var fecha = pedida.ToUniversalTime();
            fecha = fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMicrosecond));
            var previa = servicio.Etapas.LastOrDefault(e => e.Etapa < etapa);
            var siguiente = servicio.Etapas.FirstOrDefault(e => e.Etapa > etapa);
            if ((previa is not null && fecha < previa.Fecha) || (siguiente is not null && fecha > siguiente.Fecha))
            {
                ModelState.AddModelError("Etapa.Fecha",
                    "Las etapas no retroceden: la fecha debe quedar entre la de la etapa anterior y la de la siguiente.");
                return Resultado.Fallo(ValidationProblem(ModelState));
            }

            // Tampoco salen del tiempo en que el equipo fue de la empresa del servicio.
            var original = await db.Eventos.Where(e => e.Id == servicio.Id).Select(e => e.Fecha).SingleAsync(ct);
            var traslados = await db.Eventos.Where(e => e.EquipoId == equipoId && e.Tipo == TipoEvento.Traslado).Select(e => e.Fecha).ToListAsync(ct);
            if (traslados.Any(t => t <= original ? fecha < t : fecha > t))
            {
                ModelState.AddModelError("Etapa.Fecha",
                    "En esa fecha el equipo era de otra empresa. Elige una dentro del tiempo en que fue de la empresa de este servicio.");
                return Resultado.Fallo(ValidationProblem(ModelState));
            }

            if (fecha != vigente.Fecha)
            {
                anterior[VersionVigente.Fecha] = vigente.Fecha;
                nueva[VersionVigente.Fecha] = fecha;
            }
        }

        if (anterior.Count > 0)
        {
            anterior.Insert(0, VersionVigente.ClaveEtapa, nombre);
            nueva.Insert(0, VersionVigente.ClaveEtapa, nombre);
        }

        return new Resultado(ObjetivoCorreccion.Evento, servicio.Id, anterior, nueva, []);
    }

    private async Task<Resultado> CorregirCambioAsync(Guid equipoId, CorreccionCambio datos, CancellationToken ct)
    {
        var id = datos.CambioId!.Value;
        var vigente = await db.Eventos.AnyAsync(e => e.Id == id && e.EquipoId == equipoId, ct) ? await lector.CambioAsync(id, ct) : null;
        if (vigente is null)
        {
            return Resultado.Fallo(NoEncontrado("Cambio no encontrado", "Este equipo no tiene un cambio de componente con ese id."));
        }

        var (anterior, nueva) = Diferencias(
        [
            (VersionVigente.Componente, vigente.Componente, datos.Componente),
            (VersionVigente.Antes, vigente.Antes, datos.Antes),
            (VersionVigente.Despues, vigente.Despues, datos.Despues),
        ]);
        return new Resultado(ObjetivoCorreccion.Evento, id, anterior, nueva, []);
    }

    /// <summary>Aplica los datos al equipo (se guardan al final) y deja en las versiones solo lo que cambió.</summary>
    private Resultado CorregirEquipo(Equipo equipo, CorreccionEquipo datos)
    {
        if (datos.Ficha is not null && equipo.Ficha is null)
        {
            return Resultado.Fallo(Problem(title: "Equipo sin ficha",
                detail: "Este equipo no tiene ficha técnica, así que no hay ficha que corregir.",
                statusCode: StatusCodes.Status409Conflict));
        }

        var identificacionAntes = DatosEquipo.Identificacion(equipo);
        var fichaAntes = DatosEquipo.Ficha(equipo.Ficha);
        var asignadoAntes = equipo.Ficha?.AsignadoA;
        if (datos.Identificacion is { } identificacion)
        {
            DatosEquipo.AplicarIdentificacion(equipo, identificacion);
        }

        if (datos.Ficha is { } ficha)
        {
            DatosEquipo.AplicarFicha(equipo.Ficha!, ficha);
        }

        var anterior = new JsonObject();
        var nueva = new JsonObject();
        foreach (var (seccion, antes, despues) in new[]
        {
            ("identificacion", identificacionAntes, DatosEquipo.Identificacion(equipo)),
            ("ficha", fichaAntes, DatosEquipo.Ficha(equipo.Ficha)),
        })
        {
            var (a, n) = Diferencias(antes, despues);
            if (a.Count > 0)
            {
                anterior[seccion] = a;
                nueva[seccion] = n;
            }
        }

        var datosPersonales = new List<CorreccionDatoPersonal>();
        if (equipo.Ficha is { } actual && actual.AsignadoA != asignadoAntes)
        {
            datosPersonales.Add(new CorreccionDatoPersonal
            {
                Campo = CorreccionDatoPersonal.CampoAsignadoA,
                ValorAnterior = asignadoAntes,
                ValorNuevo = actual.AsignadoA,
            });
        }

        return new Resultado(ObjetivoCorreccion.Equipo, null, anterior, nueva, datosPersonales);
    }

    /// <summary>Los campos de texto que cambian (sin contar espacios de sobra), como estaban y como quedan.</summary>
    private static (JsonObject Anterior, JsonObject Nueva) Diferencias((string Clave, string? Actual, string? Pedido)[] campos)
    {
        var anterior = new JsonObject();
        var nueva = new JsonObject();
        foreach (var (clave, actual, pedido) in campos)
        {
            var valor = string.IsNullOrWhiteSpace(pedido) ? null : pedido.Trim();
            if (valor != actual)
            {
                anterior[clave] = actual;
                nueva[clave] = valor;
            }
        }

        return (anterior, nueva);
    }

    /// <summary>Las propiedades que cambian entre dos objetos JSON, como estaban y como quedan.</summary>
    private static (JsonObject Anterior, JsonObject Nueva) Diferencias(JsonObject? antes, JsonObject? despues)
    {
        var anterior = new JsonObject();
        var nueva = new JsonObject();
        if (antes is null || despues is null)
        {
            return (anterior, nueva);
        }

        foreach (var (clave, valor) in despues)
        {
            var previo = antes[clave];
            if (!JsonNode.DeepEquals(previo, valor))
            {
                anterior[clave] = previo?.DeepClone();
                nueva[clave] = valor?.DeepClone();
            }
        }

        return (anterior, nueva);
    }

    private ObjectResult NoEncontrado(string titulo, string detalle) =>
        Problem(title: titulo, detail: detalle, statusCode: StatusCodes.Status404NotFound);

    /// <summary>Lo que se corrige: las dos versiones y los datos personales, o el error que lo impide.</summary>
    private sealed record Resultado(
        ObjetivoCorreccion Objetivo, Guid? EventoCorregidoId, JsonObject Anterior, JsonObject Nueva,
        List<CorreccionDatoPersonal> DatosPersonales, IActionResult? Error = null)
    {
        public static Resultado Fallo(IActionResult error) => new(default, null, [], [], [], error);
    }
}
