// Rutas de consulta de equipos. El aislamiento por empresa lo pone la API: aquí no se filtra nada a mano.
import { pedir, pedirArchivo, type Archivo } from './cliente.ts'
import type { Atencion, Equipo, EstadoEquipo, EventoHistorial, ListaPaginada, ParteInterna, Servicio } from './tipos.ts'

export const TAMANO_LISTA = 20
/** El máximo de la API: casi ningún equipo pasa de 100 eventos, y si pasa se piden más páginas. */
export const TAMANO_HISTORIAL = 100

export interface FiltrosLista {
  pagina?: number
  tamano?: number
  buscar?: string
  estado?: EstadoEquipo
  atencion?: Atencion
  empresaId?: string
}

export function rutaLista({ pagina = 1, tamano = TAMANO_LISTA, buscar, estado, atencion, empresaId }: FiltrosLista): string {
  const parametros = new URLSearchParams({ pagina: String(pagina), tamano: String(tamano) })
  if (empresaId) parametros.set('empresaId', empresaId)
  if (atencion) parametros.set('atencion', atencion)
  if (estado) parametros.set('estado', estado)
  if (buscar) parametros.set('buscar', buscar)
  return `/api/equipos?${parametros.toString()}`
}

export const rutaEquipo = (codigo: string) => `/api/equipos/codigo/${encodeURIComponent(codigo)}`

/** La línea de vida, con lo más reciente primero. El PDF va al revés, en orden cronológico. */
export const rutaHistorial = (equipoId: string, pagina: number) =>
  `/api/equipos/${equipoId}/historial?orden=reciente&pagina=${pagina}&tamano=${TAMANO_HISTORIAL}`

export function obtenerHistorial(equipoId: string, pagina: number, senal?: AbortSignal) {
  return pedir<ListaPaginada<EventoHistorial>>(rutaHistorial(equipoId, pagina), { senal })
}

export const rutaEtiqueta = (equipo: Pick<Equipo, 'id'>) => `/api/equipos/${equipo.id}/etiqueta`
export const rutaServicio = (id: string) => `/api/servicios/${encodeURIComponent(id)}`
export const rutaFoto = (equipo: Pick<Equipo, 'id'>) => `/api/equipos/${equipo.id}/foto`
export const rutaEvidencia = (id: string) => `/api/evidencias/${id}/contenido`

export function descargarHistorialPdf(equipo: Pick<Equipo, 'id'>): Promise<Archivo> {
  return pedirArchivo(`/api/equipos/${equipo.id}/historial.pdf`)
}

/** La ficha en la app: la ruta que abre el QR. */
export const rutaFicha = (equipo: Pick<Equipo, 'codigoQr'>) => `/equipos/${encodeURIComponent(equipo.codigoQr)}`

// ---- Acciones ----

/** Cuerpo de POST /api/equipos. */
export interface NuevoEquipo {
  empresaId: string
  tipo: string
  marca: string
  modelo: string
  serial: string | null
  codigoInterno?: string | null
  /** La ficha y lo que busca el cliente los envía el técnico; qué le pasa al equipo, el cliente. */
  ficha?: Record<string, unknown>
  loQueBuscaCliente?: string
  queLePasa?: string
}

export const registrarEquipo = (cuerpo: NuevoEquipo) => pedir<Equipo>('/api/equipos', { metodo: 'POST', cuerpo })

/** Corrección de una etapa, un cambio de componente o los datos del equipo (solo admin). */
export const corregir = (equipo: Pick<Equipo, 'id'>, cuerpo: Record<string, unknown>) =>
  pedir<EventoHistorial>(`/api/equipos/${equipo.id}/correcciones`, { metodo: 'POST', cuerpo })

/** Confirma un pendiente ajustando su identificación o su ficha (se envían completas, solo si cambian). */
export const confirmarConAjustes = (equipo: Pick<Equipo, 'id'>, cuerpo: Record<string, unknown>) =>
  pedir<Equipo>(`/api/equipos/${equipo.id}/confirmacion`, { metodo: 'POST', cuerpo })

/** Un evento de la línea de vida por su id, recorriendo las páginas del historial. null si no está. */
export async function buscarEvento(equipoId: string, eventoId: string, senal?: AbortSignal): Promise<EventoHistorial | null> {
  for (let numero = 1; ; numero++) {
    const pagina = await obtenerHistorial(equipoId, numero, senal)
    const evento = pagina.elementos.find((e) => e.id === eventoId)
    if (evento) return evento
    if (numero * TAMANO_HISTORIAL >= pagina.total || pagina.elementos.length === 0) return null
  }
}

export const confirmarEquipo = (equipo: Pick<Equipo, 'id'>, loQueBuscaCliente: string) =>
  pedir<Equipo>(`/api/equipos/${equipo.id}/confirmacion`, { metodo: 'POST', cuerpo: { loQueBuscaCliente } })

export const rechazarEquipo = (equipo: Pick<Equipo, 'id'>, motivo: string) =>
  pedir<Equipo>(`/api/equipos/${equipo.id}/rechazo`, { metodo: 'POST', cuerpo: { motivo } })

export const darDeBaja = (equipo: Pick<Equipo, 'id'>, motivo: string) =>
  pedir<Equipo>(`/api/equipos/${equipo.id}/baja`, { metodo: 'POST', cuerpo: { motivo } })

export const abrirServicio = (equipo: Pick<Equipo, 'id'>, loQueBuscaCliente: string) =>
  pedir<Servicio>(`/api/equipos/${equipo.id}/servicios`, { metodo: 'POST', cuerpo: { loQueBuscaCliente } })

/** Registra la etapa que sigue: el cuerpo trae solo una de diagnostico, tratamiento o entrega. */
export const registrarEtapa = (servicio: Pick<Servicio, 'id'>, cuerpo: Record<string, unknown>) =>
  pedir<Servicio>(`/api/servicios/${servicio.id}/etapas`, { metodo: 'POST', cuerpo })

export const subirEvidencia = (servicioId: string, datos: FormData) =>
  pedir<unknown>(`/api/servicios/${servicioId}/evidencias`, { metodo: 'POST', cuerpo: datos })

export const subirFoto = (equipo: Pick<Equipo, 'id'>, datos: FormData) =>
  pedir<unknown>(`/api/equipos/${equipo.id}/foto`, { metodo: 'POST', cuerpo: datos })

export const rutaPartesInternas = (equipoId: string) => `/api/equipos/${equipoId}/interno?tamano=100`
export const rutaVersionesInternas = (eventoId: string) => `/api/eventos/${eventoId}/interno`

export const guardarParteInterna = (eventoId: string, cuerpo: Record<string, unknown>) =>
  pedir<ParteInterna>(rutaVersionesInternas(eventoId), { metodo: 'POST', cuerpo })

export function descargarOrden(servicio: Pick<Servicio, 'id'>, copias: 'cliente' | 'todas'): Promise<Archivo> {
  return pedirArchivo(`/api/servicios/${servicio.id}/orden.pdf?copias=${copias}`)
}
