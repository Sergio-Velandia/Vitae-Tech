// Simula la API con un fetch falso: cada ruta ("MÉTODO /ruta") responde con lo que diga su manejador. Una petición sin
// manejador hace fallar la prueba, para que nada llegue a la red sin que la prueba lo diga.
import { vi } from 'vitest'
import type { RespuestaTokens, Usuario } from '../api/tipos.ts'

export interface PeticionSimulada {
  metodo: string
  ruta: string
  /** La consulta (?pagina=2&buscar=...). Las rutas se simulan sin ella. */
  parametros: URLSearchParams
  cuerpo: unknown
  /** El cuerpo multipart (evidencias y foto), si lo hubo. */
  datos: FormData | undefined
  cabeceras: Headers
  credenciales: RequestCredentials | undefined
}

type Manejador = (peticion: PeticionSimulada) => Response | Promise<Response>

export function json(cuerpo: unknown, status = 200, cabeceras: Record<string, string> = {}): Response {
  return new Response(JSON.stringify(cuerpo), {
    status,
    headers: { 'Content-Type': status >= 400 ? 'application/problem+json' : 'application/json', ...cabeceras },
  })
}

export const sinContenido = () => new Response(null, { status: 204 })

export const noAutorizado = () =>
  json({ title: 'Sesión no válida', detail: 'Tu sesión terminó. Inicia sesión de nuevo.', status: 401 }, 401)

export function tokens(minutos = 15, ahora = new Date()): RespuestaTokens {
  return {
    tokenAcceso: `token-${Math.random().toString(36).slice(2)}`,
    expiraEn: new Date(ahora.getTime() + minutos * 60_000).toISOString(),
    refreshExpiraEn: new Date(ahora.getTime() + 7 * 24 * 3_600_000).toISOString(),
    tipoToken: 'Bearer',
  }
}

/** Usuario ficticio, como los del seed. */
export const usuarioCliente: Usuario = {
  id: '0b8a1f7e-0000-4000-8000-000000000001',
  nombre: 'Persona de Prueba',
  correo: 'persona@ejemplo.test',
  rol: 'cliente',
  empresas: [{ id: '0b8a1f7e-0000-4000-8000-0000000000e1', nombre: 'Papelería de Prueba', tipo: 'empresa' }],
  autorizacionPendiente: false,
}

export const usuarioAdmin: Usuario = {
  id: '0b8a1f7e-0000-4000-8000-000000000002',
  nombre: 'Técnico de Prueba',
  correo: 'tecnico@ejemplo.test',
  rol: 'admin',
  empresas: [],
  autorizacionPendiente: false,
}

export function simularApi(manejadores: Record<string, Manejador>) {
  const peticiones: PeticionSimulada[] = []
  const fetchFalso = vi.fn<typeof fetch>(async (entrada, init = {}) => {
    const url = new URL(String(entrada), 'http://localhost')
    const metodo = (init.method ?? 'GET').toUpperCase()
    const texto = typeof init.body === 'string' ? init.body : undefined
    const peticion: PeticionSimulada = {
      metodo,
      ruta: url.pathname,
      parametros: url.searchParams,
      cuerpo: texto ? JSON.parse(texto) : undefined,
      datos: init.body instanceof FormData ? init.body : undefined,
      cabeceras: new Headers(init.headers),
      credenciales: init.credentials,
    }
    peticiones.push(peticion)
    const manejador = manejadores[`${metodo} ${url.pathname}`]
    if (!manejador) throw new Error(`Petición sin simular: ${metodo} ${url.pathname}`)
    return manejador(peticion)
  })
  vi.stubGlobal('fetch', fetchFalso)
  return {
    peticiones,
    /** Cuántas veces se pidió "MÉTODO /ruta". */
    contar: (clave: string) => peticiones.filter((p) => `${p.metodo} ${p.ruta}` === clave).length,
  }
}

/** Un archivo como lo entrega la API: su tipo y, si se descarga, su nombre. */
export function archivo(contenido: string, tipo: string, nombre?: string): Response {
  const cabeceras: Record<string, string> = { 'Content-Type': tipo }
  if (nombre) cabeceras['Content-Disposition'] = `attachment; filename=${nombre}; filename*=UTF-8''${encodeURIComponent(nombre)}`
  // Texto y no Blob: el Blob de jsdom no es el de Node, y el Response de Node lo convertiría en "[object Blob]".
  return new Response(contenido, { headers: cabeceras })
}

/** Sesión abierta: la cookie sirve y /me responde. La lista de equipos responde vacía si la prueba no dice otra cosa. */
export function conSesion(extra: Record<string, Manejador> = {}) {
  return simularApi({
    'POST /api/auth/refresh': () => json(tokens()),
    'GET /api/auth/me': () => json(usuarioCliente),
    'GET /api/equipos': () => json({ elementos: [], pagina: 1, tamano: 20, total: 0 }),
    ...extra,
  })
}

/** Sin sesión: no hay cookie o ya no sirve. */
export function sinSesion(extra: Record<string, Manejador> = {}) {
  return simularApi({
    'POST /api/auth/refresh': noAutorizado,
    // Un enlace que sirve y no pide nada más; las pruebas del aviso lo cambian.
    'POST /api/invitaciones/consulta': () => json({ pideAutorizacion: false }),
    ...extra,
  })
}
