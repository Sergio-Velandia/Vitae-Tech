// Lo común de las páginas de borrado de datos.
import { ErrorApi } from '../../../api/errores.ts'
import type { MedioSolicitud } from '../../../api/contrato.gen.ts'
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

/** Como busca la API: sin distinguir mayúsculas, tildes ni espacios dobles. */
export const normalizar = (texto: string) =>
  texto.normalize('NFD').replace(/\p{Mn}/gu, '').toLowerCase().trim().replace(/\s+/g, ' ')

/** Si lo buscado es solo un pedazo del nombre: borrarlo así deja el resto en el texto ("[dato personal borrado] Inventado"). */
export function esParteDe(dato: string, nombre: string): boolean {
  const [parte, completo] = [normalizar(dato), normalizar(nombre)]
  return parte !== completo && ` ${completo} `.includes(` ${parte} `)
}

/** Cómo llegó la solicitud. Es una lista y no un texto libre porque esto no se borra: nadie puede escribir aquí un dato de la persona. */
export const MEDIO: Record<MedioSolicitud, string> = {
  correo: 'Por correo',
  telefono: 'Por teléfono',
  en_persona: 'En persona',
  otro_medio: 'Por otro medio',
}

/** Qué se borró, en palabras. Una solicitud cerrada ya no dice «todavía». */
export function borradosDe({ borrados, atendidaEn }: Pick<SolicitudDeBorrado, 'borrados' | 'atendidaEn'>): string {
  if (borrados > 0) return `${cuantos(borrados, 'dato borrado', 'datos borrados')}.`
  return atendidaEn ? 'Se cerró sin borrar nada.' : 'Todavía no se ha borrado nada.'
}

/** El error de un campo que devolvió la API, si lo hubo. */
export const errorDe = (fallo: unknown, campo: string) => (fallo instanceof ErrorApi ? fallo.errores[campo]?.[0] : undefined)
