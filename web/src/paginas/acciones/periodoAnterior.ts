// Corregir un registro de cuando el equipo era de otra empresa. Esa empresa ya no ve el equipo y su PDF es una copia del día del
// traslado, así que la corrección solo la ve el técnico: hay que decirlo antes de guardar.
import { rutaTraslados } from '../../api/equipos.ts'
import type { Equipo, TrasladoReservado } from '../../api/tipos.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'

/**
 * La empresa que tenía el equipo en esa fecha, o null si es la que lo tiene hoy (también si lo tuvo antes y volvió: ve sus registros
 * de entonces). Ninguna fecha cruza un traslado, así que manda el primero que hubo después.
 */
export function empresaDeEntonces(traslados: readonly TrasladoReservado[], fecha: string, equipo: Pick<Equipo, 'empresaId'>): string | null {
  const momento = Date.parse(fecha)
  const salida = traslados
    .filter((t) => Date.parse(t.fecha) >= momento)
    .reduce<TrasladoReservado | null>((primero, t) => (primero && Date.parse(primero.fecha) <= Date.parse(t.fecha) ? primero : t), null)
  return salida && salida.empresaOrigenId !== equipo.empresaId ? salida.empresaOrigenNombre : null
}

/** `sinSaber`: no se pudieron pedir los traslados. Corregir sigue siendo posible. */
export function usePeriodoAnterior(equipo: Equipo, fecha: string): { anterior: string | null; sinSaber: boolean } {
  const [consulta] = useConsulta<TrasladoReservado[]>(rutaTraslados(equipo.id))
  return { anterior: consulta.estado === 'lista' ? empresaDeEntonces(consulta.datos, fecha, equipo) : null, sinSaber: consulta.estado === 'error' }
}
