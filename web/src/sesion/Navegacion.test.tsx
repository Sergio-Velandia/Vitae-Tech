import { act, cleanup, screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { conSesion, json, noAutorizado, sinContenido, sinSesion, simularApi, tokens, usuarioAdmin, usuarioCliente } from '../pruebas/apiSimulada.ts'
import { renderizarApp } from '../pruebas/renderizar.tsx'

describe('navegación con y sin sesión', () => {
  it('sin sesión, una página de adentro manda a iniciar sesión y recuerda a dónde se iba', async () => {
    sinSesion()
    const { direccion } = renderizarApp('/equipos?pagina=3')

    expect(await screen.findByRole('heading', { level: 1, name: 'Iniciar sesión' })).toBeTruthy()
    expect(direccion()).toBe('/entrar?volver=%2Fequipos%3Fpagina%3D3')
  })

  it('con la cookie de una sesión anterior entra sin pedir datos', async () => {
    const api = conSesion()
    renderizarApp('/equipos')

    expect(await screen.findByRole('heading', { level: 1, name: 'Equipos' })).toBeTruthy()
    expect(screen.getByText(usuarioCliente.nombre)).toBeTruthy()
    expect(api.contar('POST /api/auth/refresh')).toBe(1)
  })

  it('la raíz lleva a la lista de equipos', async () => {
    conSesion()
    const { direccion } = renderizarApp('/')
    await waitFor(() => expect(direccion()).toBe('/equipos'))
  })

  describe('al iniciar la aplicación', () => {
    it('sin sesión (la renovación responde 401) va directo a iniciar sesión', async () => {
      sinSesion()
      const { direccion } = renderizarApp('/')

      expect(await screen.findByRole('heading', { level: 1, name: 'Iniciar sesión' })).toBeTruthy()
      expect(direccion()).toBe('/entrar')
      expect(screen.queryByRole('heading', { name: 'El sistema tuvo un error' })).toBeNull()
    })

    it('con la API caída y sin red (fetch no obtiene respuesta) muestra sin conexión', async () => {
      simularApi({ 'POST /api/auth/refresh': () => Promise.reject(new TypeError('Failed to fetch')) })
      renderizarApp('/')

      expect(await screen.findByRole('heading', { level: 1, name: 'Sin conexión con el servidor' })).toBeTruthy()
    })

    it.each([502, 503, 504])('con la API caída detrás del proxy (%i) muestra sin conexión', async (status) => {
      simularApi({ 'POST /api/auth/refresh': () => new Response('', { status }) })
      renderizarApp('/')

      expect(await screen.findByRole('heading', { level: 1, name: 'Sin conexión con el servidor' })).toBeTruthy()
    })

    it.each([
      [500, 'un error real de la API'],
      [415, 'una respuesta que no corresponde (por ejemplo, una API desactualizada)'],
    ])('con %i (%s) muestra el error del sistema', async (status) => {
      simularApi({ 'POST /api/auth/refresh': () => json({ title: 'Error', status }, status) })
      renderizarApp('/')

      expect(await screen.findByRole('heading', { level: 1, name: 'El sistema tuvo un error' })).toBeTruthy()
    })
  })

  it('sin conexión al cargar muestra el recuadro del sistema y reintenta', async () => {
    let intentos = 0
    simularApi({
      'POST /api/auth/refresh': () => (++intentos === 1 ? Promise.reject(new TypeError('Failed to fetch')) : json(tokens())),
      'GET /api/auth/me': () => json(usuarioCliente),
    })
    const { usuario } = renderizarApp('/equipos')

    expect(await screen.findByRole('heading', { name: 'Sin conexión con el servidor' })).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Reintentar' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Equipos' })).toBeTruthy()
  })

  it('demasiadas peticiones (429) piden esperar, al cargar y en una consulta', async () => {
    const demasiadas = () => json({ title: 'Demasiados intentos' }, 429, { 'Retry-After': '42' })
    simularApi({ 'POST /api/auth/refresh': demasiadas })
    renderizarApp('/equipos')
    expect(await screen.findByRole('heading', { name: 'Espera un momento' })).toBeTruthy()
    expect(screen.getByText(/Vuelve a intentarlo en 42 segundos/)).toBeTruthy()
    cleanup()

    simularApi({
      'POST /api/auth/refresh': () => json(tokens()),
      'GET /api/auth/me': () => json(usuarioCliente),
      'GET /api/equipos': demasiadas,
    })
    renderizarApp('/equipos')
    expect(await screen.findByRole('heading', { level: 2, name: 'Espera un momento' })).toBeTruthy()
  })

  it.each([
    ['/equipos', 'Equipos'],
    ['/equipos/nuevo', 'Equipos'],
    ['/equipos/VT-PRUE0001/baja', 'Equipos'],
    ['/revision', 'Equipos'],
    ['/panel', 'Panel'],
    ['/administracion/usuarios', 'Administración'],
  ])('en %s, el menú marca "%s" y nada más', async (ruta, seccion) => {
    conSesion({ 'GET /api/auth/me': () => json(usuarioAdmin) })
    renderizarApp(ruta)
    const menu = await screen.findByRole('navigation', { name: 'Principal' })
    expect([...menu.querySelectorAll('[aria-current="page"]')].map((e) => e.textContent)).toEqual([seccion])
  })

  it('un error del servidor al cargar lo dice el recuadro del sistema', async () => {
    simularApi({ 'POST /api/auth/refresh': () => json({ title: 'Error' }, 500) })
    renderizarApp('/equipos')

    expect(await screen.findByRole('heading', { name: 'El sistema tuvo un error' })).toBeTruthy()
  })

  it('mientras comprueba la sesión muestra la pantalla de carga', async () => {
    // La renovación queda en espera hasta el final: la que está en curso se comparte, así que la prueba la cierra.
    let responder: (respuesta: Response) => void = () => {}
    simularApi({ 'POST /api/auth/refresh': () => new Promise<Response>((r) => (responder = r)) })
    renderizarApp('/equipos')

    const carga = await screen.findByRole('status')
    expect(carga.textContent).toContain('Comprobando la sesión')

    responder(noAutorizado())
    expect(await screen.findByRole('heading', { level: 1, name: 'Iniciar sesión' })).toBeTruthy()
  })

  it('iniciar sesión tiene una sola región principal mientras carga y después', async () => {
    let responder: (respuesta: Response) => void = () => {}
    simularApi({ 'POST /api/auth/refresh': () => new Promise<Response>((r) => (responder = r)) })
    renderizarApp('/entrar')

    await screen.findByRole('status')
    expect(document.querySelectorAll('main')).toHaveLength(1)

    responder(noAutorizado())
    await screen.findByRole('heading', { level: 1, name: 'Iniciar sesión' })
    expect(document.querySelectorAll('main')).toHaveLength(1)
    expect(document.querySelectorAll('#contenido')).toHaveLength(1)
  })

  it('cerrar sesión revoca la cookie en la API y vuelve a iniciar sesión', async () => {
    const api = conSesion({ 'POST /api/auth/logout': sinContenido })
    const { usuario, direccion } = renderizarApp('/equipos')

    await usuario.click(await screen.findByRole('button', { name: 'Cerrar sesión' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Iniciar sesión' })).toBeTruthy()
    expect(direccion()).toBe('/entrar')
    expect(api.peticiones.find((p) => p.ruta === '/api/auth/logout')?.credenciales).toBe('include')
  })

  it('al cerrar sesión desde una ficha no ofrece volver a ella; quien entra después llega a su inicio', async () => {
    let quien = usuarioAdmin
    conSesion({
      'GET /api/auth/me': () => json(quien),
      'GET /api/equipos/codigo/VT-PRUE0001': () => json({ title: 'No encontrado' }, 404),
      'POST /api/auth/logout': sinContenido,
      'POST /api/auth/login': () => json(tokens()),
    })
    const { usuario, direccion, enrutador } = renderizarApp('/equipos/VT-PRUE0001')
    await screen.findByText('Equipo no encontrado')
    await usuario.click(screen.getByRole('button', { name: 'Cerrar sesión' }))
    await screen.findByRole('heading', { level: 1, name: 'Iniciar sesión' })
    expect(direccion()).toBe('/entrar')

    // Tampoco al volver atrás con el navegador.
    await act(() => enrutador.navigate('/equipos/VT-PRUE0001'))
    await screen.findByRole('heading', { level: 1, name: 'Iniciar sesión' })
    expect(direccion()).toBe('/entrar')

    quien = usuarioCliente
    await usuario.type(screen.getByLabelText('Correo'), 'persona@ejemplo.test')
    await usuario.type(screen.getByLabelText('Contraseña'), 'Clave-de-prueba-1{Enter}')
    await screen.findByRole('heading', { level: 1, name: 'Equipos' })
    expect(direccion()).toBe('/equipos')
  })

  it('si cerrar sesión falla por conexión, avisa que la sesión sigue abierta', async () => {
    conSesion({ 'POST /api/auth/logout': () => Promise.reject(new TypeError('Failed to fetch')) })
    const { usuario, direccion } = renderizarApp('/equipos')

    await usuario.click(await screen.findByRole('button', { name: 'Cerrar sesión' }))

    const alerta = await screen.findByRole('alert')
    expect(alerta.textContent).toContain('tu sesión sigue abierta')
    expect(direccion()).toBe('/equipos')
  })

  it('si la sesión termina a mitad de uso, manda a iniciar sesión con el aviso', async () => {
    let renovaciones = 0
    simularApi({
      'POST /api/auth/refresh': () => (++renovaciones === 1 ? json(tokens()) : noAutorizado()),
      'GET /api/auth/me': () => json(usuarioCliente),
    })
    renderizarApp('/equipos')
    await screen.findByRole('heading', { level: 1, name: 'Equipos' })

    // Otra petición con sesión encuentra el token vencido y la cookie revocada.
    const { olvidarToken, obtenerUsuario } = await import('../api/cliente.ts')
    olvidarToken()
    await obtenerUsuario().catch(() => {})

    expect(await screen.findByText('Tu sesión terminó. Inicia sesión de nuevo para seguir donde ibas.')).toBeTruthy()
  })

  it('una dirección que no existe muestra el recuadro del sistema con una salida', async () => {
    sinSesion()
    renderizarApp('/no-existe')

    expect(await screen.findByRole('heading', { level: 1, name: 'Esta página no existe' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Ir a la lista de equipos' }).getAttribute('href')).toBe('/equipos')
    expect(screen.getByText('/no-existe')).toBeTruthy()
  })
})
