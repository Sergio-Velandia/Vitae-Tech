import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { conSesion, json, sinSesion, tokens, usuarioCliente } from '../pruebas/apiSimulada.ts'
import { renderizarApp } from '../pruebas/renderizar.tsx'

const credencialesIncorrectas = () =>
  json({ title: 'Credenciales no válidas', detail: 'El correo o la contraseña no son correctos.', status: 401 }, 401)

describe('iniciar sesión', () => {
  it('sin datos no envía nada: marca los dos campos, los describe y pone el foco en el primero', async () => {
    const api = sinSesion()
    const { usuario } = renderizarApp('/entrar')

    await usuario.click(await screen.findByRole('button', { name: 'Iniciar sesión' }))

    const correo = screen.getByLabelText('Correo')
    expect(correo.getAttribute('aria-invalid')).toBe('true')
    expect(document.activeElement).toBe(correo)
    expect(document.getElementById(correo.getAttribute('aria-describedby') ?? '')?.textContent).toBe('Escribe tu correo.')
    expect(screen.getByLabelText('Contraseña').getAttribute('aria-invalid')).toBe('true')
    expect(screen.getByText('Escribe tu contraseña.')).toBeTruthy()
    expect(api.contar('POST /api/auth/login')).toBe(0)
  })

  it('revisa el correo al salir del campo, no mientras se escribe', async () => {
    sinSesion()
    const { usuario } = renderizarApp('/entrar')
    const correo = await screen.findByLabelText('Correo')

    await usuario.type(correo, 'persona@')
    expect(correo.getAttribute('aria-invalid')).toBeNull()

    await usuario.tab()
    expect(correo.getAttribute('aria-invalid')).toBe('true')
    expect(screen.getByText(/Ese correo no está completo/)).toBeTruthy()

    await usuario.type(correo, 'ejemplo.test')
    expect(correo.getAttribute('aria-invalid')).toBeNull()
  })

  it('con credenciales incorrectas muestra el mensaje de la API y se queda', async () => {
    sinSesion({ 'POST /api/auth/login': credencialesIncorrectas })
    const { usuario, direccion } = renderizarApp('/entrar')

    await usuario.type(await screen.findByLabelText('Correo'), 'persona@ejemplo.test')
    await usuario.type(screen.getByLabelText('Contraseña'), 'no-es-esta')
    await usuario.click(screen.getByRole('button', { name: 'Iniciar sesión' }))

    expect(await screen.findByText('El correo o la contraseña no son correctos.')).toBeTruthy()
    expect(direccion()).toBe('/entrar')
  })

  it('con demasiados intentos dice cuánto esperar', async () => {
    sinSesion({ 'POST /api/auth/login': () => json({ title: 'Demasiados intentos' }, 429, { 'Retry-After': '37' }) })
    const { usuario } = renderizarApp('/entrar')

    await usuario.type(await screen.findByLabelText('Correo'), 'persona@ejemplo.test')
    await usuario.type(screen.getByLabelText('Contraseña'), 'clave')
    await usuario.click(screen.getByRole('button', { name: 'Iniciar sesión' }))

    expect(await screen.findByText('Demasiados intentos seguidos. Espera 37 segundos y vuelve a intentarlo.')).toBeTruthy()
  })

  it('al entrar vuelve a la página que se estaba pidiendo', async () => {
    const api = sinSesion({
      'POST /api/auth/login': () => json(tokens()),
      'GET /api/auth/me': () => json(usuarioCliente),
    })
    const { usuario, direccion } = renderizarApp('/entrar?volver=%2Fequipos%3Fpagina%3D2')

    await usuario.type(await screen.findByLabelText('Correo'), '  persona@ejemplo.test ')
    await usuario.type(screen.getByLabelText('Contraseña'), 'una clave de prueba')
    await usuario.click(screen.getByRole('button', { name: 'Iniciar sesión' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Equipos' })).toBeTruthy()
    expect(direccion()).toBe('/equipos?pagina=2')
    const login = api.peticiones.find((p) => p.ruta === '/api/auth/login')
    expect(login?.cuerpo).toEqual({ correo: 'persona@ejemplo.test', contrasena: 'una clave de prueba' })
    expect(login?.credenciales).toBe('include')
  })

  it('un ?volver= hacia otro sitio lleva a la lista de equipos', async () => {
    sinSesion({
      'POST /api/auth/login': () => json(tokens()),
      'GET /api/auth/me': () => json(usuarioCliente),
    })
    const { usuario, direccion } = renderizarApp('/entrar?volver=https%3A%2F%2Fotro-sitio.example')

    await usuario.type(await screen.findByLabelText('Correo'), 'persona@ejemplo.test')
    await usuario.type(screen.getByLabelText('Contraseña'), 'una clave de prueba')
    await usuario.click(screen.getByRole('button', { name: 'Iniciar sesión' }))

    await waitFor(() => expect(direccion()).toBe('/equipos'))
  })

  it('si viene del QR dice qué equipo va a ver', async () => {
    sinSesion()
    renderizarApp('/entrar?volver=%2Fequipos%2FVT-TREB0001')

    expect(await screen.findByText('VT-TREB0001')).toBeTruthy()
    expect(screen.getByText(/Inicia sesión para ver el equipo/)).toBeTruthy()
  })

  it('sin conexión al enviar lo dice el recuadro del sistema y conserva lo escrito', async () => {
    sinSesion({ 'POST /api/auth/login': () => Promise.reject(new TypeError('Failed to fetch')) })
    const { usuario } = renderizarApp('/entrar')

    await usuario.type(await screen.findByLabelText('Correo'), 'persona@ejemplo.test')
    await usuario.type(screen.getByLabelText('Contraseña'), 'clave')
    await usuario.click(screen.getByRole('button', { name: 'Iniciar sesión' }))

    const alerta = await screen.findByRole('alert')
    expect(alerta.textContent).toContain('Sin conexión con el servidor')
    expect((screen.getByLabelText('Correo') as HTMLInputElement).value).toBe('persona@ejemplo.test')
  })

  it('la etiqueta de ejemplo no comparte pantalla con el recuadro del sistema', async () => {
    sinSesion({ 'POST /api/auth/login': () => Promise.reject(new TypeError('Failed to fetch')) })
    const { usuario } = renderizarApp('/entrar')
    await usuario.type(await screen.findByLabelText('Correo'), 'persona@ejemplo.test')
    expect(document.querySelector('img[src="/etiqueta-ejemplo.svg"]')).toBeTruthy()

    await usuario.type(screen.getByLabelText('Contraseña'), 'Clave-de-prueba-1{Enter}')
    await screen.findByRole('heading', { name: 'Sin conexión con el servidor' })
    expect(document.querySelector('img[src="/etiqueta-ejemplo.svg"]')).toBeNull()
  })

  it('con una sesión abierta no pide datos: va directo al destino', async () => {
    conSesion()
    const { direccion } = renderizarApp('/entrar')

    await waitFor(() => expect(direccion()).toBe('/equipos'))
  })

  it('el botón de la contraseña la muestra y la vuelve a ocultar', async () => {
    sinSesion()
    const { usuario } = renderizarApp('/entrar')
    const contrasena = await screen.findByLabelText('Contraseña')
    const boton = screen.getByRole('button', { name: 'Mostrar contraseña' })

    await usuario.click(boton)
    expect(contrasena.getAttribute('type')).toBe('text')
    expect(boton.getAttribute('aria-pressed')).toBe('true')

    await usuario.click(boton)
    expect(contrasena.getAttribute('type')).toBe('password')
  })
})
