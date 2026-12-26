// Cómo se lee un evento sin abrirlo.
import { Archive, ArrowRightLeft, Ban, Camera, ClipboardCheck, Cpu, PenLine, Plus, Wrench, type LucideIcon } from 'lucide-react'
import type { CambioComponente, EventoHistorial, Servicio } from '../../api/tipos.ts'
import { diaYMes, fecha, NOMBRE_ETAPA, numeroOrden, partesDeFecha } from '../../utilidades/formato.ts'
import { queCorrige, tituloDeFoto } from './correccion.ts'

interface Resumen {
  icono: LucideIcon
  titulo: string
  resumen: string | null
}

/** Un icono por tipo de evento, siempre con su título en texto, y lo principal en una línea. */
export function resumir(evento: EventoHistorial, codigo: string, porId: Map<string, EventoHistorial>): Resumen {
  switch (evento.tipo) {
    case 'alta':
      return { icono: Plus, titulo: 'Alta', resumen: evento.rolAutor === 'admin' ? 'Registro del equipo' : 'Lo registró el cliente' }
    case 'confirmacion':
      return { icono: ClipboardCheck, titulo: 'Confirmación', resumen: 'El técnico activó el equipo' }
    case 'rechazo':
      return { icono: Ban, titulo: 'Rechazo', resumen: evento.motivo }
    case 'baja':
      return { icono: Archive, titulo: 'Baja', resumen: evento.motivo }
    case 'traslado':
      return { icono: ArrowRightLeft, titulo: 'Traslado', resumen: 'Cambió de empresa' }
    case 'servicio':
      return {
        icono: Wrench,
        titulo: evento.servicio ? `Servicio N.º ${numeroOrden(evento.servicio.numeroOrden)}` : 'Servicio',
        resumen: evento.servicio && estadoDelServicio(evento.servicio, partesDeFecha(evento.fecha).anio),
      }
    case 'cambio_componente':
      return { icono: Cpu, ...resumirCambio(evento.cambio, codigo) }
    case 'correccion': {
      const foto = evento.correccion && tituloDeFoto(evento.correccion)
      return foto
        ? { icono: Camera, titulo: foto, resumen: evento.correccion?.motivo ?? null }
        : { icono: PenLine, titulo: 'Corrección', resumen: evento.correccion && queCorrige(evento.correccion, porId, true) }
    }
    default:
      return { icono: PenLine, titulo: 'Evento', resumen: null }
  }
}

/** En qué va o cuándo se entregó. El año solo se dice si no es el del ingreso, que ya se lee al lado. */
function estadoDelServicio(servicio: Servicio, anio: number): string {
  if (!servicio.entregado) return `En curso, en ${NOMBRE_ETAPA[servicio.etapaActual]}`
  const entrega = servicio.etapas.find((etapa) => etapa.etapa === 'entrega')
  if (!entrega) return 'Entregado'
  return `Entregado el ${partesDeFecha(entrega.fecha).anio === anio ? diaYMes(entrega.fecha) : fecha(entrega.fecha)}`
}

function resumirCambio(cambio: CambioComponente | null, codigo: string): Omit<Resumen, 'icono'> {
  if (!cambio) return { titulo: 'Cambio de componente', resumen: null }
  if (cambio.equipoCodigo !== codigo) {
    return cambio.equipoOrigenCodigo === codigo
      ? { titulo: 'Pieza que salió de este equipo', resumen: `${cambio.componente}, pasó a ${cambio.equipoCodigo ?? 'otro equipo'}` }
      : { titulo: 'Pieza que llegó de otro equipo', resumen: `${cambio.componente}, vino de ${cambio.equipoCodigo ?? 'otro equipo'}` }
  }
  const { antes, despues } = cambio
  const que = antes && despues ? `${antes} pasó a ${despues}` : despues ? `se instaló ${despues}` : `se retiró ${antes}`
  return { titulo: 'Cambio de componente', resumen: `${cambio.componente}: ${que}` }
}
