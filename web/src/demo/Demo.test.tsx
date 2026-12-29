// La app compilada para la demo. En las demás pruebas ES_DEMO es false, y ninguna ve nada de esto.
import { act, fireEvent, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { conSesion, json, noAutorizado, sinSesion, tokens, usuarioAdmin } from '../pruebas/apiSimulada.ts'
import { renderizarApp } from '../pruebas/renderizar.tsx'

vi.mock('./modo.ts', () => ({ ES_DEMO: true }))

// 21:05 UTC son las 16:05 en Colombia.
const estado = (reiniciadaEn = '2026-12-29T19:05:00Z', reiniciaEn = '2026-12-29T21:05:00Z') => json({ reiniciadaEn, reiniciaEn })
const DEMO = { 'GET /api/demo': () => estado() }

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

  it.each(['/administracion/usuarios/nuevo', '/administracion/empresas/nueva', '/administracion/borrados/nueva', '/equipos/VT-EJEMPLO1/foto'])(
    'en %s dice que no está disponible antes de llenar nada',
    async (ruta) => {
      conSesion({ ...DEMO, 'GET /api/auth/me': () => json(usuarioAdmin) })
      renderizarApp(ruta)

      expect(await screen.findByRole('heading', { level: 1, name: 'No disponible en la demo' })).toBeTruthy()
    },
  )
})
