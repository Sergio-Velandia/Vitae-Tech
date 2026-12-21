// Rutas de consulta de equipos. El aislamiento por empresa lo pone la API: aquí no se filtra nada a mano.
import { pedir, pedirArchivo, type Archivo } from './cliente.ts'
import type { Equipo, EventoHistorial, ListaPaginada } from './tipos.ts'

export const TAMANO_LISTA = 20
/** El máximo de la API: casi ningún equipo pasa de 100 eventos, y si pasa se piden más páginas. */
export const TAMANO_HISTORIAL = 100

export function rutaLista(pagina: number, buscar: string): string {
  const parametros = new URLSearchParams({ pagina: String(pagina), tamano: String(TAMANO_LISTA) })
  if (buscar) parametros.set('buscar', buscar)
  return `/api/equipos?${parametros.toString()}`
}

export const rutaEquipo = (codigo: string) => `/api/equipos/codigo/${encodeURIComponent(codigo)}`

export function obtenerHistorial(equipoId: string, pagina: number, senal?: AbortSignal) {
  return pedir<ListaPaginada<EventoHistorial>>(
    `/api/equipos/${equipoId}/historial?pagina=${pagina}&tamano=${TAMANO_HISTORIAL}`,
    { senal },
  )
}

export const rutaEtiqueta = (equipo: Pick<Equipo, 'id'>) => `/api/equipos/${equipo.id}/etiqueta`
export const rutaFoto = (equipo: Pick<Equipo, 'id'>) => `/api/equipos/${equipo.id}/foto`
export const rutaEvidencia = (id: string) => `/api/evidencias/${id}/contenido`

export function descargarHistorialPdf(equipo: Pick<Equipo, 'id'>): Promise<Archivo> {
  return pedirArchivo(`/api/equipos/${equipo.id}/historial.pdf`)
}
