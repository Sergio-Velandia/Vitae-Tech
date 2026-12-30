// Cliente de la API.
//
// - El token de acceso vive solo en esta variable (memoria): se pierde al recargar y se recupera con la cookie.
// - El refresh token va en la cookie HttpOnly vitae_sesion, que el navegador manda solo a /api/auth.
// - La API rota el refresh en cada renovación y, si alguien presenta uno usado hace más de 10 segundos, revoca TODAS las
//   sesiones del usuario. Por eso nunca hay dos renovaciones a la vez: en esta pestaña se comparte la que esté en curso,
//   y entre pestañas se turnan con un candado de Web Locks, así cada una manda la cookie que dejó la anterior.
// - Si la respuesta de una renovación se pierde, se repite una vez enseguida, dentro de esos 10 segundos: la API
//   devuelve la misma sesión.
import { ErrorApi, ErrorDelSistema, ErrorSinConexion, SesionTerminada } from './errores.ts'
import type { DetalleProblema, InvitacionConsultada, RespuestaTokens, Usuario } from './tipos.ts'

/** Vacío en desarrollo: Vite reenvía /api a la API y el navegador ve un solo origen. */
const BASE = (import.meta.env.VITE_API_URL ?? '').replace(/\/+$/, '')

/** Se renueva un poco antes de que venza, para no gastar una petición en un 401 seguro. */
const MARGEN_MS = 30_000

/** Cuánto se espera una renovación antes de repetirla. Deja tiempo de sobra dentro de los 10 segundos de la API. */
const PLAZO_RENOVACION_MS = 5_000

const CANDADO = 'vitae-sesion'

interface TokenEnMemoria {
  valor: string
  /** Vencimiento según el reloj de este equipo, corregido con la hora del servidor. */
  venceEn: number
}

let token: TokenEnMemoria | null = null
let renovacionEnCurso: Promise<boolean> | null = null
const alTerminar = new Set<() => void>()
const alPedirAutorizacion = new Set<() => void>()

/** Avisa cuando la sesión termina a mitad de uso (venció o la cerraron en otro lado). Devuelve cómo dejar de escuchar. */
export function escucharFinDeSesion(alTerminarSesion: () => void): () => void {
  alTerminar.add(alTerminarSesion)
  return () => {
    alTerminar.delete(alTerminarSesion)
  }
}

/**
 * Avisa cuando la API responde que a la persona le falta autorizar el uso de sus datos: puede pasar a mitad de uso, si se publicó un
 * aviso con un cambio importante.
 */
export function escucharAutorizacionPendiente(alPedirla: () => void): () => void {
  alPedirAutorizacion.add(alPedirla)
  return () => {
    alPedirAutorizacion.delete(alPedirla)
  }
}

export function olvidarToken(): void {
  token = null
}

function guardarToken(respuesta: RespuestaTokens, horaServidor: string | null): void {
  // El celular puede tener la hora corrida: se mide cuánto le queda al token según el servidor y se cuenta desde ahora.
  const ahoraServidor = horaServidor ? Date.parse(horaServidor) : Number.NaN
  const restante = Date.parse(respuesta.expiraEn) - (Number.isNaN(ahoraServidor) ? Date.now() : ahoraServidor)
  token = { valor: respuesta.tokenAcceso, venceEn: Date.now() + restante }
}

function terminarSesion(): never {
  token = null
  for (const avisar of alTerminar) avisar()
  throw new SesionTerminada()
}

async function enviar(url: string, init: RequestInit): Promise<Response> {
  try {
    return await fetch(`${BASE}${url}`, init)
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ErrorSinConexion()
  }
}

/**
 * 502, 503 y 504 los responde un intermediario (el proxy de Vite en desarrollo, el proxy inverso al publicar) cuando la
 * API no contesta: para quien usa la app es lo mismo que no tener conexión. La API nunca los usa (su límite de intentos
 * responde 429).
 */
const SIN_RESPUESTA_DE_LA_API = new Set([502, 503, 504])

async function errorDe(respuesta: Response): Promise<Error> {
  if (SIN_RESPUESTA_DE_LA_API.has(respuesta.status)) return new ErrorSinConexion()
  if (respuesta.status >= 500) return new ErrorDelSistema(respuesta.status)
  let problema: DetalleProblema = {}
  if (respuesta.headers.get('Content-Type')?.includes('json')) {
    try {
      problema = (await respuesta.json()) as DetalleProblema
    } catch {
      // Cuerpo que no es JSON válido: queda el error sin detalle.
    }
  }
  const reintentar = Number.parseInt(respuesta.headers.get('Retry-After') ?? '', 10)
  return new ErrorApi(respuesta.status, problema, Number.isNaN(reintentar) ? undefined : reintentar)
}

function conCandado<T>(tarea: () => Promise<T>): Promise<T> {
  const candados = globalThis.navigator?.locks
  return candados ? candados.request(CANDADO, tarea) : tarea()
}

async function pedirRenovacion(): Promise<boolean> {
  try {
    return await intentarRenovacion(AbortSignal.timeout(PLAZO_RENOVACION_MS))
  } catch (error) {
    if (error instanceof ErrorApi || error instanceof ErrorDelSistema) throw error
    return intentarRenovacion()
  }
}

async function intentarRenovacion(senal?: AbortSignal): Promise<boolean> {
  const respuesta = await enviar('/api/auth/refresh', { method: 'POST', credentials: 'include', signal: senal })
  if (respuesta.ok) {
    guardarToken((await respuesta.json()) as RespuestaTokens, respuesta.headers.get('Date'))
    return true
  }
  if (respuesta.status === 401) {
    token = null
    return false
  }
  throw await errorDe(respuesta)
}

/**
 * Pide un token nuevo con la cookie. Devuelve false si no hay sesión (no hay cookie o ya no sirve). Si ya hay una
 * renovación en curso, espera esa en lugar de mandar otra.
 */
export function renovarSesion(): Promise<boolean> {
  renovacionEnCurso ??= conCandado(pedirRenovacion).finally(() => {
    renovacionEnCurso = null
  })
  return renovacionEnCurso
}

export type Metodo = 'GET' | 'POST' | 'PUT' | 'DELETE'

export interface OpcionesPedido {
  metodo?: Metodo
  cuerpo?: unknown
  senal?: AbortSignal
}

function conToken(ruta: string, opciones: OpcionesPedido, acepta: string): Promise<Response> {
  const cabeceras: Record<string, string> = { Accept: acepta }
  if (token) cabeceras.Authorization = `Bearer ${token.valor}`
  // Un archivo va en multipart: el navegador pone el Content-Type con su separador.
  const esFormulario = opciones.cuerpo instanceof FormData
  if (opciones.cuerpo !== undefined && !esFormulario) cabeceras['Content-Type'] = 'application/json'
  return enviar(ruta, {
    method: opciones.metodo ?? 'GET',
    headers: cabeceras,
    body:
      opciones.cuerpo === undefined ? undefined : esFormulario ? (opciones.cuerpo as FormData) : JSON.stringify(opciones.cuerpo),
    signal: opciones.senal,
  })
}

async function asegurarToken(): Promise<void> {
  if (!(await renovarSesion())) terminarSesion()
}

/** Petición con sesión. Renueva el token si hace falta y, ante un 401, renueva y reintenta una vez. */
async function conSesion(ruta: string, opciones: OpcionesPedido, acepta: string): Promise<Response> {
  if (!token || token.venceEn - Date.now() < MARGEN_MS) await asegurarToken()

  let respuesta = await conToken(ruta, opciones, acepta)
  if (respuesta.status === 401) {
    await asegurarToken()
    respuesta = await conToken(ruta, opciones, acepta)
    if (respuesta.status === 401) terminarSesion()
  }

  if (!respuesta.ok) {
    const error = await errorDe(respuesta)
    if (error instanceof ErrorApi && error.codigo === 'autorizacion_pendiente') for (const avisar of alPedirAutorizacion) avisar()
    throw error
  }
  return respuesta
}

/** Lo público (el aviso de privacidad, una invitación): sin token, así funciona igual con sesión, sin ella o con una vencida. */
export async function pedirSinSesion<T>(ruta: string, opciones: OpcionesPedido = {}): Promise<T> {
  const conCuerpo = opciones.cuerpo !== undefined
  const respuesta = await enviar(ruta, {
    method: opciones.metodo ?? 'GET',
    headers: { Accept: 'application/json', ...(conCuerpo && { 'Content-Type': 'application/json' }) },
    body: conCuerpo ? JSON.stringify(opciones.cuerpo) : undefined,
    signal: opciones.senal,
  })
  if (!respuesta.ok) throw await errorDe(respuesta)
  return respuesta.status === 204 ? (undefined as T) : ((await respuesta.json()) as T)
}

export async function pedir<T>(ruta: string, opciones: OpcionesPedido = {}): Promise<T> {
  const respuesta = await conSesion(ruta, opciones, 'application/json')
  if (respuesta.status === 204) return undefined as T
  return (await respuesta.json()) as T
}

/** Un archivo que entregó la API: el contenido y el nombre que ella le puso (Content-Disposition), si lo trae. */
export interface Archivo {
  contenido: Blob
  nombre: string | null
}

/**
 * Descarga con sesión un archivo protegido (foto, evidencia, etiqueta, PDF). Va con el token como cualquier otra
 * petición: esas rutas nunca se abren con su URL directa, porque el navegador no mandaría el token y la API
 * respondería 401.
 */
export async function pedirArchivo(ruta: string, senal?: AbortSignal): Promise<Archivo> {
  const respuesta = await conSesion(ruta, { senal }, '*/*')
  return { contenido: await respuesta.blob(), nombre: nombreDeArchivo(respuesta.headers.get('Content-Disposition')) }
}

/**
 * El nombre del archivo en Content-Disposition: primero filename* (UTF-8, RFC 6266), luego filename. Solo el nombre,
 * sin carpetas, para que nadie pueda proponer una ruta.
 */
export function nombreDeArchivo(cabecera: string | null): string | null {
  if (!cabecera) return null
  let nombre: string | null = null
  const extendido = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(cabecera)
  if (extendido?.[1]) {
    try {
      nombre = decodeURIComponent(extendido[1].trim())
    } catch {
      nombre = null
    }
  }
  if (!nombre) {
    const simple = /filename\s*=\s*(?:"([^"]*)"|([^;]+))/i.exec(cabecera)
    nombre = (simple?.[1] ?? simple?.[2])?.trim() ?? null
  }
  const limpio = nombre?.split(/[\\/]/).pop()?.trim()
  return limpio ? limpio : null
}

export const iniciarSesion = (correo: string, contrasena: string) =>
  abrirSesion('/api/auth/login', { headers: { 'Content-Type': 'application/json', Accept: 'application/json' }, body: JSON.stringify({ correo, contrasena }) })

export type PerfilDemo = 'tecnico' | 'cliente'

/** Entra sin contraseña. Solo la API de la demo tiene esta ruta: en cualquier otra responde 404. */
export const entrarEnLaDemo = (perfil: PerfilDemo) => abrirSesion(`/api/demo/entrada/${perfil}`, { headers: { Accept: 'application/json' } })

async function abrirSesion(ruta: string, init: RequestInit): Promise<void> {
  const respuesta = await enviar(ruta, { ...init, method: 'POST', credentials: 'include' })
  if (!respuesta.ok) throw await errorDe(respuesta)
  guardarToken((await respuesta.json()) as RespuestaTokens, respuesta.headers.get('Date'))
}

/**
 * Cierra la sesión en la API (revoca el refresh y borra la cookie). Usa el mismo candado que la renovación: si otra
 * pestaña está renovando, espera a que termine y cierra la sesión nueva, no la que ya rotó.
 */
export async function cerrarSesion(): Promise<void> {
  await conCandado(async () => {
    const respuesta = await enviar('/api/auth/logout', { method: 'POST', credentials: 'include' })
    if (!respuesta.ok) throw await errorDe(respuesta)
  })
  token = null
}

export function obtenerUsuario(senal?: AbortSignal): Promise<Usuario> {
  return pedir<Usuario>('/api/auth/me', { senal })
}

/** Si el enlace sirve y si hay que autorizar el uso de los datos al usarlo. No lo gasta. */
export const consultarInvitacion = (tokenInvitacion: string, senal?: AbortSignal) =>
  pedirSinSesion<InvitacionConsultada>('/api/invitaciones/consulta', { metodo: 'POST', cuerpo: { token: tokenInvitacion }, senal })

/** `versionAviso`: la del aviso que la persona leyó y autorizó; null si no hacía falta. */
export const aceptarInvitacion = (tokenInvitacion: string, contrasena: string, versionAviso: number | null) =>
  pedirSinSesion<undefined>('/api/invitaciones/aceptar', {
    metodo: 'POST',
    cuerpo: { token: tokenInvitacion, contrasena, versionAviso, acepto: versionAviso !== null },
  })
