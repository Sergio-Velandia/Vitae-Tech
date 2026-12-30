// La app compilada para la demo. En las demás pruebas ES_DEMO es false, y ninguna ve nada de esto.
import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { conSesion, json, noAutorizado, sinSesion, tokens, usuarioAdmin } from '../pruebas/apiSimulada.ts'
import { RUTA_EQUIPO } from '../pruebas/accionesDePrueba.ts'
import { equipoDePrueba } from '../pruebas/equiposDePrueba.ts'
import { renderizarApp } from '../pruebas/renderizar.tsx'

vi.mock('./modo.ts', () => ({ ES_DEMO: true }))

// 21:05 UTC son las 16:05 en Colombia.
const estado = (reiniciadaEn = '2026-12-29T19:05:00Z', reiniciaEn = '2026-12-29T21:05:00Z') => json({ reiniciadaEn, reiniciaEn })
const DEMO = {
  'GET /api/demo': () => estado(),
  'GET /api/demo/etiqueta': () => json({ codigo: 'VT-PRUE0001', svg: '<svg xmlns="http://www.w3.org/2000/svg"/>' }),
}

beforeEach(() => {
  vi.stubGlobal('ResizeObserver', class {
    observe() {}
    disconnect() {}
  })
})

/** Como volver a la pestaña de la demo: el aviso pregunta de una vez. */
const volverALaPestana = () => act(async () => void fireEvent(document, new Event('visibilitychange')))

describe('la demo', () => {
  it.each(['/entrar', '/privacidad', '/una-pagina-que-no-existe'])('en %s avisa que otros ven lo escrito y a qué hora se borra', async (ruta) => {
    sinSesion({ ...DEMO, 'GET /api/privacidad': () => new Response('', { status: 503 }) })
    renderizarApp(ruta)

    const aviso = await screen.findByRole('complementary', { name: 'Aviso de la demo' })
    expect(aviso.textContent).toContain('otras personas ven lo que escribes, así que no pongas datos reales')
    await waitFor(() => expect(aviso.textContent).toContain('Todo se borra a las 16:05, hora de Colombia.'))
  })

  it('se entra eligiendo un papel, sin correo ni contraseña', async () => {
    const api = sinSesion({
      ...DEMO,
      'POST /api/demo/entrada/tecnico': () => json(tokens()),
      'GET /api/auth/me': () => json(usuarioAdmin),
      'GET /api/equipos': () => json({ elementos: [], pagina: 1, tamano: 20, total: 0 }),
    })
    const { usuario, direccion } = renderizarApp('/entrar')

    await usuario.click(await screen.findByRole('button', { name: 'Entrar como técnico' }))

    await waitFor(() => expect(direccion()).toBe('/panel'))
    expect(screen.queryByLabelText('Contraseña')).toBeNull()
    expect(api.contar('POST /api/auth/login')).toBe(0)
  })

  it('dice qué es Vitae Tech y quién la hizo, y su etiqueta es la de un equipo que existe', async () => {
    sinSesion(DEMO)
    renderizarApp('/entrar')

    expect(await screen.findByText('Vitae Tech guarda la hoja de vida de cada computador: qué se le hizo, cuándo y por qué.')).toBeTruthy()
    expect((await screen.findByRole('img', { name: /^Etiqueta del equipo VT-PRUE0001/ })).getAttribute('src')).toMatch(/^data:image\/svg\+xml,/)
    expect(screen.getByRole('link', { name: 'ábrela aquí' }).getAttribute('href')).toBe('/equipos/VT-PRUE0001')
    expect(screen.getByText(/^Hecho por Sergio Ramírez/)).toBeTruthy()
    expect(['portafolio', 'código en GitHub'].map((name) => screen.getByRole('link', { name }).getAttribute('href'))).toEqual([
      'https://sergio-velandia.dev/mi-portafolio/',
      'https://github.com/Sergio-Velandia/Vitae-Tech',
    ])
  })

  it('sin la etiqueta, se entra igual', async () => {
    const api = sinSesion({ ...DEMO, 'GET /api/demo/etiqueta': () => json({ title: 'Sin etiqueta de ejemplo', status: 404 }, 404) })
    renderizarApp('/entrar')

    await waitFor(() => expect(api.contar('GET /api/demo/etiqueta')).toBeGreaterThan(0))
    await waitFor(() => expect(screen.queryByText(/Cada equipo lleva su etiqueta/)).toBeNull())
    expect(screen.getByRole('button', { name: 'Entrar como cliente' })).toBeTruthy()
  })

  it('quien escanea la etiqueta elige primero el papel y llega a ese equipo', async () => {
    let dentro = false
    sinSesion({
      ...DEMO,
      [RUTA_EQUIPO]: () => json(equipoDePrueba),
      'POST /api/demo/entrada/tecnico': () => {
        dentro = true
        return json(tokens())
      },
      'GET /api/auth/me': () => (dentro ? json(usuarioAdmin) : noAutorizado()),
    })
    const { usuario, direccion } = renderizarApp('/equipos/VT-PRUE0001')

    expect((await screen.findByText(/^Elige un papel y abrimos el equipo/)).textContent).toContain('VT-PRUE0001')
    expect(direccion()).toBe('/entrar?volver=%2Fequipos%2FVT-PRUE0001')
    await usuario.click(screen.getByRole('button', { name: 'Entrar como técnico' }))

    await waitFor(() => expect(direccion()).toBe('/equipos/VT-PRUE0001'))
    // La ficha que abre es la de ese equipo.
    expect(await screen.findByRole('heading', { level: 1, name: 'Marca Ficticia Modelo X1' })).toBeTruthy()
  })

  it('si no se puede entrar, dice por qué y deja volver a intentarlo', async () => {
    sinSesion({ ...DEMO, 'POST /api/demo/entrada/cliente': () => json({ title: 'Demasiadas peticiones', detail: 'Espera 20 segundos.', status: 429 }, 429) })
    const { usuario } = renderizarApp('/entrar')

    await usuario.click(await screen.findByRole('button', { name: 'Entrar como cliente' }))

    expect(await screen.findByText('Espera 20 segundos.')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Entrar como cliente' })).toBeTruthy()
  })

  it('si se reinicia mientras alguien la usa, lo explica, ofrece volver a entrar y no deja borradores', async () => {
    let reiniciada = false
    const api = conSesion({
      'GET /api/demo': () => (reiniciada ? estado('2026-12-29T21:05:00Z', '2026-12-29T23:05:00Z') : estado()),
      'POST /api/auth/refresh': () => (reiniciada ? noAutorizado() : json(tokens())),
      'GET /api/auth/me': () => (reiniciada ? noAutorizado() : json(usuarioAdmin)),
    })
    const { direccion } = renderizarApp('/equipos')
    expect(await screen.findByRole('heading', { level: 1, name: 'Equipos' })).toBeTruthy()
    await waitFor(() => expect(api.contar('GET /api/demo')).toBe(1))
    sessionStorage.setItem('vitae-borrador:alguien:algo', '{}')

    // Mientras nada cambie, nadie sale.
    await volverALaPestana()
    expect(direccion()).toBe('/equipos')

    reiniciada = true
    await volverALaPestana()

    expect(await screen.findByText(/La demo se reinició: todo volvió a los datos de ejemplo/)).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Entrar como técnico' })).toBeTruthy()
    // No vuelve a la página en la que estaba, que puede ser de un equipo borrado.
    expect(direccion()).toBe('/entrar?motivo=sesion-terminada')
    expect(sessionStorage).toHaveLength(0)
    expect(screen.queryByText('El sistema tuvo un error')).toBeNull()
  })

  it.each([
    ['/administracion/usuarios/nuevo', 'Ver los equipos', '/equipos'],
    ['/administracion/empresas/nueva', 'Ver los equipos', '/equipos'],
    ['/administracion/borrados/nueva', 'Ver los equipos', '/equipos'],
    ['/equipos/VT-EJEMPLO1/foto', 'Volver al equipo', '/equipos/VT-EJEMPLO1'],
    ['/equipos/VT-EJEMPLO1/servicios/s1/evidencia', 'Volver al equipo', '/equipos/VT-EJEMPLO1'],
  ])(
    'en %s dice que no está disponible antes de llenar nada, y ofrece "%s"',
    async (ruta, boton, destino) => {
      conSesion({ ...DEMO, 'GET /api/auth/me': () => json(usuarioAdmin) })
      renderizarApp(ruta)

      expect(await screen.findByRole('heading', { level: 1, name: 'No disponible en la demo' })).toBeTruthy()
      expect(screen.getByRole('link', { name: boton }).getAttribute('href')).toBe(destino)
    },
  )
})
