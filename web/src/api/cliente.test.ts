import { describe, expect, it, vi } from 'vitest'
import { archivo, json, noAutorizado, simularApi, tokens, usuarioCliente } from '../pruebas/apiSimulada.ts'
import {
  cerrarSesion,
  escucharFinDeSesion,
  iniciarSesion,
  nombreDeArchivo,
  obtenerUsuario,
  pedir,
  pedirArchivo,
  renovarSesion,
} from './cliente.ts'
import { ErrorApi, ErrorDelSistema, ErrorSinConexion, SesionTerminada } from './errores.ts'

describe('cliente de la API', () => {
  it('renueva una sola vez aunque varias peticiones necesiten token a la vez', async () => {
    // La API revoca todas las sesiones si recibe dos veces el mismo refresh: nunca puede haber dos renovaciones juntas.
    const api = simularApi({
      'POST /api/auth/refresh': () => json(tokens()),
      'GET /api/auth/me': () => json(usuarioCliente),
    })

    await Promise.all([obtenerUsuario(), obtenerUsuario(), pedir('/api/auth/me'), renovarSesion()])

    expect(api.contar('POST /api/auth/refresh')).toBe(1)
    expect(api.contar('GET /api/auth/me')).toBe(3)
  })

  it('manda el token en Authorization y la cookie solo a /api/auth', async () => {
    const respuesta = tokens()
    const api = simularApi({
      'POST /api/auth/refresh': () => json(respuesta),
      'GET /api/auth/me': () => json(usuarioCliente),
    })

    await obtenerUsuario()

    const [refresh, me] = api.peticiones
    expect(refresh?.credenciales).toBe('include')
    expect(me?.cabeceras.get('Authorization')).toBe(`Bearer ${respuesta.tokenAcceso}`)
    expect(me?.credenciales).toBeUndefined()
  })

  it('ante un 401 renueva el token y reintenta una vez', async () => {
    let llamadasMe = 0
    const api = simularApi({
      'POST /api/auth/refresh': () => json(tokens()),
      'GET /api/auth/me': () => (++llamadasMe === 1 ? noAutorizado() : json(usuarioCliente)),
    })

    expect(await obtenerUsuario()).toEqual(usuarioCliente)
    expect(api.contar('POST /api/auth/refresh')).toBe(2)
    expect(api.contar('GET /api/auth/me')).toBe(2)
  })

  it('si la cookie ya no sirve, la sesión termina y se avisa', async () => {
    simularApi({ 'POST /api/auth/refresh': noAutorizado })
    const aviso = vi.fn<() => void>()
    const dejarDeEscuchar = escucharFinDeSesion(aviso)

    await expect(obtenerUsuario()).rejects.toBeInstanceOf(SesionTerminada)
    expect(aviso).toHaveBeenCalledOnce()
    dejarDeEscuchar()
  })

  it('no renueva en cada petición aunque el reloj del equipo esté corrido', async () => {
    // El servidor dice que son las 00:00 del 1 de enero y el token vence 15 minutos después. Sin corregir con la hora
    // del servidor, este equipo (con otra fecha) lo vería vencido y renovaría antes de cada petición.
    const horaServidor = new Date('2026-01-01T00:00:00Z')
    const api = simularApi({
      'POST /api/auth/refresh': () => json(tokens(15, horaServidor), 200, { Date: horaServidor.toUTCString() }),
      'GET /api/auth/me': () => json(usuarioCliente),
    })

    await obtenerUsuario()
    await obtenerUsuario()

    expect(api.contar('POST /api/auth/refresh')).toBe(1)
  })

  it('sin respuesta del servidor es ErrorSinConexion', async () => {
    vi.stubGlobal('fetch', vi.fn<typeof fetch>(() => Promise.reject(new TypeError('Failed to fetch'))))
    await expect(renovarSesion()).rejects.toBeInstanceOf(ErrorSinConexion)
  })

  it('si la respuesta de una renovación se pierde, la repite una vez y la sesión sigue', async () => {
    let llamadas = 0
    const api = simularApi({
      'POST /api/auth/refresh': () => {
        if (++llamadas === 1) throw new TypeError('Failed to fetch')
        return json(tokens())
      },
    })

    expect(await renovarSesion()).toBe(true)
    expect(api.contar('POST /api/auth/refresh')).toBe(2)
  })

  it('una renovación que no responde se repite a los 5 segundos, dentro del margen de la API', async () => {
    const plazos: number[] = []
    const vencido = new AbortController()
    vi.spyOn(AbortSignal, 'timeout').mockImplementation((ms) => {
      plazos.push(ms)
      return vencido.signal
    })
    let llamadas = 0
    vi.stubGlobal(
      'fetch',
      vi.fn<typeof fetch>((_, init) => {
        if (++llamadas > 1) return Promise.resolve(json(tokens()))
        return new Promise((_resolver, rechazar) => {
          init?.signal?.addEventListener('abort', () => rechazar(new DOMException('Plazo vencido', 'TimeoutError')))
        })
      }),
    )

    const renovacion = renovarSesion()
    await vi.waitFor(() => expect(llamadas).toBe(1))
    vencido.abort()

    expect(await renovacion).toBe(true)
    expect(llamadas).toBe(2)
    expect(plazos).toEqual([5000])
    vi.restoreAllMocks()
  })

  it('un 500 o un 429 no se repiten', async () => {
    for (const status of [500, 429]) {
      const api = simularApi({ 'POST /api/auth/refresh': () => json({ title: 'Error' }, status) })
      await expect(renovarSesion()).rejects.toBeInstanceOf(Error)
      expect(api.contar('POST /api/auth/refresh')).toBe(1)
    }
  })

  it('un 500 de la API es ErrorDelSistema', async () => {
    simularApi({ 'POST /api/auth/refresh': () => json({ title: 'Error' }, 500) })
    await expect(renovarSesion()).rejects.toBeInstanceOf(ErrorDelSistema)
  })

  it.each([502, 503, 504])('un %i del proxy (la API no contesta) es ErrorSinConexion', async (status) => {
    simularApi({ 'POST /api/auth/refresh': () => new Response('', { status }) })
    await expect(renovarSesion()).rejects.toBeInstanceOf(ErrorSinConexion)
  })

  it('un 429 trae los segundos de Retry-After', async () => {
    simularApi({ 'POST /api/auth/login': () => json({ title: 'Demasiados intentos' }, 429, { 'Retry-After': '42' }) })

    const error = await iniciarSesion('persona@ejemplo.test', 'clave').catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ErrorApi)
    expect((error as ErrorApi).reintentarEnSegundos).toBe(42)
  })

  it('los errores de un campo se encuentran sin importar las mayúsculas', () => {
    const error = new ErrorApi(400, { errors: { Contrasena: ['Muy corta.'] } })
    expect(error.erroresDe('contrasena')).toEqual(['Muy corta.'])
    expect(error.erroresDe('token')).toEqual([])
  })

  it('la renovación y el cierre de sesión se turnan con el mismo candado entre pestañas', async () => {
    const candados: string[] = []
    vi.stubGlobal('navigator', {
      locks: {
        request: (nombre: string, tarea: () => Promise<unknown>) => {
          candados.push(nombre)
          return tarea()
        },
      },
    })
    simularApi({
      'POST /api/auth/refresh': () => json(tokens()),
      'POST /api/auth/logout': () => new Response(null, { status: 204 }),
    })

    await renovarSesion()
    await cerrarSesion()

    expect(candados).toEqual(['vitae-sesion', 'vitae-sesion'])
  })

  it('cerrar sesión borra el token de la memoria: lo que sigue pide una renovación', async () => {
    const api = simularApi({
      'POST /api/auth/refresh': () => json(tokens()),
      'POST /api/auth/logout': () => new Response(null, { status: 204 }),
      'GET /api/auth/me': () => json(usuarioCliente),
    })

    await obtenerUsuario()
    await cerrarSesion()
    await obtenerUsuario()

    expect(api.contar('POST /api/auth/refresh')).toBe(2)
  })

  describe('archivos protegidos', () => {
    it('se piden con el token y, ante un 401, se renueva y se reintenta una vez', async () => {
      let llamadas = 0
      const api = simularApi({
        'POST /api/auth/refresh': () => json(tokens()),
        'GET /api/equipos/x/foto': () => (++llamadas === 1 ? noAutorizado() : archivo('jpeg', 'image/jpeg')),
      })

      const { contenido, nombre } = await pedirArchivo('/api/equipos/x/foto')

      expect(await contenido.text()).toBe('jpeg')
      expect(contenido.type).toBe('image/jpeg')
      expect(nombre).toBeNull()
      expect(api.contar('POST /api/auth/refresh')).toBe(2)
      const pedidas = api.peticiones.filter((p) => p.ruta === '/api/equipos/x/foto')
      expect(pedidas.map((p) => p.cabeceras.get('Authorization')?.startsWith('Bearer '))).toEqual([true, true])
    })

    it('un 404 es ErrorApi, como en cualquier otra petición', async () => {
      simularApi({
        'POST /api/auth/refresh': () => json(tokens()),
        'GET /api/equipos/x/foto': () => json({ title: 'Foto no encontrada', status: 404 }, 404),
      })
      await expect(pedirArchivo('/api/equipos/x/foto')).rejects.toBeInstanceOf(ErrorApi)
    })

    it.each([
      ["attachment; filename=historial-VT-TREB0001.pdf; filename*=UTF-8''historial-VT-TREB0001.pdf", 'historial-VT-TREB0001.pdf'],
      ["attachment; filename*=UTF-8''orden%20n%C2%BA%201.pdf", 'orden nº 1.pdf'],
      ['attachment; filename="evidencia 1.txt"', 'evidencia 1.txt'],
      ['attachment; filename=../../secreto.txt', 'secreto.txt'],
      ["attachment; filename*=UTF-8''..%5C..%5Cotro.pdf", 'otro.pdf'],
      ["attachment; filename*=UTF-8''%E0%A4%A", null],
      ['inline', null],
      [null, null],
    ])('el nombre del archivo de %s es %s', (cabecera, esperado) => {
      expect(nombreDeArchivo(cabecera)).toBe(esperado)
    })
  })
})
