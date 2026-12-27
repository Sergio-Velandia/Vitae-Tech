// Lo común de las páginas de borrado de datos.
import { ErrorApi } from '../../../api/errores.ts'
import type { SolicitudDeBorrado } from '../../../api/tipos.ts'
import { dia, fecha } from '../../../utilidades/formato.ts'

export const LISTA = '/administracion/borrados'
export const rutaDe = (solicitud: Pick<SolicitudDeBorrado, 'id'>) => `${LISTA}/${solicitud.id}`

/** El día de hoy en Colombia, como lo pide un campo de fecha. */
export const hoy = () => new Date(Date.now() - 5 * 3_600_000).toISOString().slice(0, 10)

export const cuantos = (n: number, uno: string, varios: string) => (n === 1 ? `1 ${uno}` : `${n} ${varios}`)

/** En qué va una solicitud, en palabras. */
export function estadoDe({ atendidaEn, limite }: SolicitudDeBorrado): string {
  if (atendidaEn) return `Cerrada el ${fecha(atendidaEn)}`
  return limite < hoy() ? `Vencida: el límite era el ${dia(limite)}` : `Abierta. Atiéndela a más tardar el ${dia(limite)}`
}

export const validarMotivo = (motivo: string) =>
  !motivo.trim() ? 'Escribe el motivo.' : motivo.trim().length < 5 ? 'Escribe al menos 5 caracteres.' : undefined

/** El error de un campo que devolvió la API, si lo hubo. */
export const errorDe = (fallo: unknown, campo: string) => (fallo instanceof ErrorApi ? fallo.errores[campo]?.[0] : undefined)
