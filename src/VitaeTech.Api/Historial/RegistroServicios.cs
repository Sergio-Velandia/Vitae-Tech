using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Dominio;

namespace VitaeTech.Api.Historial;

/// <summary>
/// Arma servicios, etapas y cambios de componente sobre el contexto, sin guardar. Lo usan el historial (abrir y avanzar
/// un servicio) y el inventario (el alta del admin y la confirmación abren el primer servicio). Solo lo llama el admin.
/// </summary>
public sealed class RegistroServicios(VitaeDbContext db, IContextoUsuario contexto, TimeProvider reloj)
{
    private Guid Autor => contexto.UsuarioId!.Value;

    public DateTimeOffset Ahora => reloj.GetUtcNow();

    /// <summary>Abre un servicio en Ingreso y lo agrega al contexto.</summary>
    public EventoServicio Abrir(Equipo equipo, string loQueBuscaCliente, DateTimeOffset fecha)
    {
        var evento = new EventoServicio
        {
            EquipoId = equipo.Id,
            EmpresaId = equipo.EmpresaId,
            Fecha = fecha,
            AutorId = Autor,
            RolAutor = Rol.Admin,
            Servicio = new Servicio { LoQueBuscaCliente = loQueBuscaCliente.Trim() },
        };
        evento.Servicio.Etapas.Add(new EtapaServicio { Etapa = Etapa.Ingreso, Fecha = fecha, AutorId = Autor });
        db.Eventos.Add(evento);
        return evento;
    }

    /// <summary>
    /// Cuándo llegó el equipo a su empresa actual, si vino de otra. Lo que se anota después de trabajar no puede ser de antes:
    /// quedaría a nombre de la empresa equivocada y ella lo leería.
    /// </summary>
    public Task<DateTimeOffset?> LlegadaPorTrasladoAsync(Guid equipoId, CancellationToken ct) =>
        db.Eventos.Where(e => e.EquipoId == equipoId && e.Tipo == TipoEvento.Traslado).MaxAsync(e => (DateTimeOffset?)e.Fecha, ct);

    /// <summary>True si el equipo tiene un servicio sin entregar.</summary>
    public Task<bool> TieneServicioAbiertoAsync(Guid equipoId, CancellationToken ct) =>
        db.Servicios.AnyAsync(s => s.Evento.EquipoId == equipoId && !s.Etapas.Any(e => e.Etapa == Etapa.Entrega), ct);

    /// <summary>
    /// Agrega al servicio las etapas que vengan, en orden, después de una etapa con fecha <paramref name="fechaAnterior"/>.
    /// En Tratamiento registra también los cambios de componente y actualiza la ficha del equipo (que debe venir cargada).
    /// Si algo no es válido, lo anota en <paramref name="errores"/> y devuelve false; el llamador no debe guardar.
    /// </summary>
    public async Task<bool> AgregarEtapasAsync(Servicio servicio, Equipo equipo, DateTimeOffset fechaAnterior,
        DatosDiagnostico? diagnostico, DatosTratamiento? tratamiento, DatosEntrega? entrega, ModelStateDictionary errores,
        CancellationToken ct)
    {
        // Todo lo que se registra cambia la versión del equipo: quien lo tenga abierto desde antes se entera al guardar.
        db.Entry(equipo).Property(e => e.Estado).IsModified = true;
        var anterior = fechaAnterior;

        if (diagnostico is not null)
        {
            var fecha = diagnostico.Fecha ?? Ahora;
            if (!EnOrden(fecha, anterior, "Diagnostico", errores))
            {
                return false;
            }

            AgregarEtapa(servicio, new EtapaServicio
            {
                Etapa = Etapa.Diagnostico,
                Fecha = fecha,
                AutorId = Autor,
                Diagnostico = diagnostico.Diagnostico.Trim(),
                SolucionPropuesta = diagnostico.SolucionPropuesta.Trim(),
                Observacion = Opcional(diagnostico.Observacion),
            });
            anterior = fecha;
        }

        if (tratamiento is not null)
        {
            var fecha = tratamiento.Fecha ?? Ahora;
            if (!EnOrden(fecha, anterior, "Tratamiento", errores)
                || !await RegistrarCambiosAsync(servicio, equipo, tratamiento.Cambios ?? [], fecha, errores, ct))
            {
                return false;
            }

            AgregarEtapa(servicio, new EtapaServicio
            {
                Etapa = Etapa.Tratamiento,
                Fecha = fecha,
                AutorId = Autor,
                LoQueSeHizo = tratamiento.LoQueSeHizo.Trim(),
                Motivo = tratamiento.Motivo.Trim(),
                Observacion = Opcional(tratamiento.Observacion),
            });
            anterior = fecha;
        }

        if (entrega is not null)
        {
            var fecha = entrega.Fecha ?? Ahora;
            if (!EnOrden(fecha, anterior, "Entrega", errores))
            {
                return false;
            }

            AgregarEtapa(servicio, new EtapaServicio
            {
                Etapa = Etapa.Entrega,
                Fecha = fecha,
                AutorId = Autor,
                Observacion = Opcional(entrega.Observacion),
            });
        }

        return true;
    }

    private async Task<bool> RegistrarCambiosAsync(Servicio servicio, Equipo equipo, IReadOnlyList<DatosCambio> cambios,
        DateTimeOffset fecha, ModelStateDictionary errores, CancellationToken ct)
    {
        // Los equipos de origen y destino deben ser otros equipos de la misma empresa.
        var relacionados = cambios.SelectMany(c => new[] { c.EquipoOrigenId, c.EquipoDestinoId }).OfType<Guid>().Distinct().ToList();
        var empresas = relacionados.Count == 0
            ? []
            : await db.Equipos.AsNoTracking().Where(e => relacionados.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.EmpresaId, ct);
        bool Valido(Guid? id) => id is not { } valor || (valor != equipo.Id && empresas.GetValueOrDefault(valor) == equipo.EmpresaId);

        for (var i = 0; i < cambios.Count; i++)
        {
            var cambio = cambios[i];
            var prefijo = $"Tratamiento.Cambios[{i}]";
            if (!Valido(cambio.EquipoOrigenId))
            {
                errores.AddModelError($"{prefijo}.EquipoOrigenId", "El equipo de origen debe ser otro equipo de la misma empresa.");
            }

            if (!Valido(cambio.EquipoDestinoId))
            {
                errores.AddModelError($"{prefijo}.EquipoDestinoId", "El equipo de destino debe ser otro equipo de la misma empresa.");
            }

            if (cambio.CampoFicha is not null && equipo.Ficha is null)
            {
                errores.AddModelError($"{prefijo}.CampoFicha",
                    "El equipo no tiene ficha técnica: registra el cambio sin campo de la ficha o corrige antes la ficha.");
            }
        }

        if (!errores.IsValid)
        {
            return false;
        }

        foreach (var cambio in cambios)
        {
            if (cambio.CampoFicha is { } campo)
            {
                CamposFicha.Aplicar(equipo.Ficha!, campo, cambio.ValorFicha!);
            }

            db.Eventos.Add(new EventoCambioComponente
            {
                EquipoId = equipo.Id,
                EmpresaId = equipo.EmpresaId,
                Fecha = fecha,
                AutorId = Autor,
                RolAutor = Rol.Admin,
                Cambio = new CambioComponente
                {
                    Servicio = servicio,
                    Clase = cambio.Clase!.Value,
                    Componente = cambio.Componente.Trim(),
                    Antes = Opcional(cambio.Antes),
                    Despues = Opcional(cambio.Despues),
                    CampoFicha = cambio.CampoFicha,
                    EquipoOrigenId = cambio.EquipoOrigenId,
                    EquipoDestinoId = cambio.EquipoDestinoId,
                },
            });
        }

        return true;
    }

    /// <summary>
    /// Agrega la etapa como fila nueva. Solo añadirla a <c>servicio.Etapas</c> no basta: si el servicio ya estaba
    /// guardado, EF ve un Id asignado y la toma por existente (haría un UPDATE que no afecta ninguna fila).
    /// </summary>
    private void AgregarEtapa(Servicio servicio, EtapaServicio etapa)
    {
        servicio.Etapas.Add(etapa);
        db.EtapasServicio.Add(etapa);
    }

    private static bool EnOrden(DateTimeOffset fecha, DateTimeOffset anterior, string etapa, ModelStateDictionary errores)
    {
        if (fecha >= anterior)
        {
            return true;
        }

        errores.AddModelError($"{etapa}.Fecha", "La fecha no puede ser anterior a la de la etapa previa del servicio.");
        return false;
    }

    private static string? Opcional(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
