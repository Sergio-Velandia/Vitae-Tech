import type { Rol } from '../api/tipos.ts'

/** A dónde va la persona al iniciar sesión si no venía de ningún lado: la raíz la lleva al inicio de su rol. */
export const INICIO = '/'

/** El inicio de cada rol: el panel para el técnico y la lista de equipos para el cliente. */
export const inicioDe = (rol: Rol) => (rol === 'admin' ? '/panel' : '/equipos')

const ORIGEN_FICTICIO = 'https://vitae.invalid'
const RUTAS_DE_ACCESO = new Set(['/entrar', '/invitacion'])

/**
 * Convierte el parámetro ?volver= en una ruta de esta misma aplicación. Cualquier otra cosa (otro sitio, "//otro",
 * "javascript:", una ruta de acceso) lleva al inicio: un enlace armado por un tercero no puede sacar a nadie de aquí
 * después de iniciar sesión.
 */
export function destinoSeguro(volver: string | null | undefined): string {
  if (!volver?.startsWith('/')) return INICIO
  let url: URL
  try {
    url = new URL(volver, ORIGEN_FICTICIO)
  } catch {
    return INICIO
  }
  if (url.origin !== ORIGEN_FICTICIO || RUTAS_DE_ACCESO.has(url.pathname)) return INICIO
  return `${url.pathname}${url.search}${url.hash}`
}

/** Ruta de inicio de sesión que, al entrar, devuelve a `desde`. */
export function rutaEntrar(desde: string, sesionTerminada = false): string {
  const parametros = new URLSearchParams()
  if (desde !== INICIO) parametros.set('volver', desde)
  if (sesionTerminada) parametros.set('motivo', 'sesion-terminada')
  const consulta = parametros.toString()
  return consulta ? `/entrar?${consulta}` : '/entrar'
}

/** Si el destino es la ficha de un equipo (lo que abre el QR), su código. */
export function codigoDeEquipo(destino: string): string | null {
  const coincidencia = /^\/equipos\/([^/?#]+)$/.exec(destino.split(/[?#]/)[0] ?? '')
  if (!coincidencia?.[1] || coincidencia[1] === 'nuevo') return null
  try {
    return decodeURIComponent(coincidencia[1])
  } catch {
    return null
  }
}
