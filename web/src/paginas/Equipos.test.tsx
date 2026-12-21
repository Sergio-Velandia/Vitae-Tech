import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Equipo } from '../api/tipos.ts'
import { conSesion, json, usuarioCliente, type PeticionSimulada } from '../pruebas/apiSimulada.ts'
import { equipoDePrueba, pagina } from '../pruebas/equiposDePrueba.ts'
import { renderizarApp } from '../pruebas/renderizar.tsx'

function equipos(cantidad: number, desde = 1): Equipo[] {
  return Array.from({ length: cantidad }, (_, i) => {
    const numero = String(desde + i).padStart(4, '0')
    return { ...equipoDePrueba, id: `equipo-${numero}`, codigoQr: `VT-PRUE${numero}` }
  })
}

const pedidasALaLista = (peticiones: PeticionSimulada[]) =>
  peticiones.filter((p) => p.ruta === '/api/equipos').map((p) => Object.fromEntries(p.parametros))

describe('lista de equipos', () => {
  it('lista los equipos con su código, enlace a la ficha y cuántos son', async () => {
    conSesion({ 'GET /api/equipos': () => json(pagina(equipos(2), 2, 1, 20)) })
    renderizarApp('/equipos')

    const enlace = await screen.findByRole('link', { name: /VT-PRUE0001/ })
    expect(enlace.getAttribute('href')).toBe('/equipos/VT-PRUE0001')
    expect(within(enlace).getByText('Marca Ficticia Modelo X1')).toBeTruthy()
    expect(within(enlace).getByText('Portátil. Activo.')).toBeTruthy()
    expect(screen.getByText('2 equipos.')).toBeTruthy()
    // Con una sola empresa no se repite su nombre en cada equipo.
    expect(within(enlace).queryByText('Papelería de Prueba')).toBeNull()
  })

  it('con varias empresas muestra de cuál es cada equipo', async () => {
    conSesion({
      'GET /api/auth/me': () =>
        json({ ...usuarioCliente, empresas: [...usuarioCliente.empresas, { id: 'otra', nombre: 'Otra Empresa', tipo: 'empresa' }] }),
      'GET /api/equipos': () => json(pagina(equipos(1), 1, 1, 20)),
    })
    renderizarApp('/equipos')

    const enlace = await screen.findByRole('link', { name: /VT-PRUE0001/ })
    expect(within(enlace).getByText('Papelería de Prueba')).toBeTruthy()
  })

  it('va por páginas y la página queda en la URL', async () => {
    const api = conSesion({
      'GET /api/equipos': (p) => {
        const numero = Number(p.parametros.get('pagina'))
        return json(pagina(equipos(numero === 3 ? 5 : 20, (numero - 1) * 20 + 1), 45, numero, 20))
      },
    })
    const { usuario, direccion } = renderizarApp('/equipos')

    await screen.findByText('Página 1 de 3')
    expect(screen.queryByRole('link', { name: 'Página anterior' })).toBeNull()
    await usuario.click(screen.getByRole('link', { name: 'Página siguiente' }))
    await screen.findByText('Página 2 de 3')
    expect(direccion()).toBe('/equipos?pagina=2')
    expect(await screen.findByRole('link', { name: /VT-PRUE0021/ })).toBeTruthy()

    expect(pedidasALaLista(api.peticiones)).toEqual([
      { pagina: '1', tamano: '20' },
      { pagina: '2', tamano: '20' },
    ])
  })

  it('una página escrita a mano fuera de rango ofrece volver a la primera', async () => {
    conSesion({ 'GET /api/equipos': () => json(pagina([], 3, 9, 20)) })
    renderizarApp('/equipos?pagina=9')

    expect(await screen.findByRole('heading', { name: 'Esta página está vacía' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Ir a la primera página' }).getAttribute('href')).toBe('/equipos')
  })

  it('busca por código desde la página 1 y la búsqueda queda en la URL', async () => {
    const api = conSesion({
      'GET /api/equipos': (p) => json(p.parametros.get('buscar') ? pagina(equipos(1), 1, 1, 20) : pagina(equipos(20), 45, 2, 20)),
    })
    const { usuario, direccion } = renderizarApp('/equipos?pagina=2')
    await screen.findByText('Página 2 de 3')

    await usuario.type(screen.getByLabelText('Buscar por código'), '  prue0001 ')
    await usuario.click(screen.getByRole('button', { name: 'Buscar' }))

    await screen.findByText(/1 equipo/)
    expect(direccion()).toBe('/equipos?buscar=prue0001')
    // El formulario va dentro de <search>, el punto de referencia de búsqueda (jsdom aún no le da su rol).
    expect(screen.getByLabelText('Buscar por código').closest('search')).toBeTruthy()
    expect(pedidasALaLista(api.peticiones).at(-1)).toEqual({ pagina: '1', tamano: '20', buscar: 'prue0001' })
  })

  it('una búsqueda sin resultados lo dice y ofrece quitarla', async () => {
    conSesion({ 'GET /api/equipos': (p) => json(p.parametros.get('buscar') ? pagina([], 0, 1, 20) : pagina(equipos(1), 1, 1, 20)) })
    const { usuario, direccion } = renderizarApp('/equipos?buscar=XYZ')

    expect(await screen.findByRole('heading', { name: 'Ningún equipo coincide' })).toBeTruthy()
    await usuario.click(screen.getByRole('link', { name: 'Quitar la búsqueda' }))

    await screen.findByRole('link', { name: /VT-PRUE0001/ })
    expect(direccion()).toBe('/equipos')
    expect((screen.getByLabelText('Buscar por código') as HTMLInputElement).value).toBe('')
  })

  it('sin equipos muestra el estado vacío', async () => {
    conSesion()
    renderizarApp('/equipos')
    expect(await screen.findByRole('heading', { name: 'Todavía no hay equipos' })).toBeTruthy()
  })

  it('sin respuesta de la API lo dice y reintenta', async () => {
    let caida = true
    const api = conSesion({
      'GET /api/equipos': () => (caida ? new Response('', { status: 503 }) : json(pagina(equipos(1), 1, 1, 20))),
    })
    const { usuario } = renderizarApp('/equipos')

    expect(await screen.findByRole('heading', { level: 1, name: 'Equipos' })).toBeTruthy()
    await screen.findByRole('heading', { level: 2, name: 'Sin conexión con el servidor' })
    caida = false
    await usuario.click(screen.getByRole('button', { name: 'Reintentar' }))

    await screen.findByRole('link', { name: /VT-PRUE0001/ })
    await waitFor(() => expect(api.contar('GET /api/equipos')).toBe(2))
  })
})
