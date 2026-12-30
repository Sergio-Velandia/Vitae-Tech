import { screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { conSesion, json, usuarioAdmin, type PeticionSimulada } from '../pruebas/apiSimulada.ts'
import { equipoDePrueba, pagina } from '../pruebas/equiposDePrueba.ts'
import { renderizarApp } from '../pruebas/renderizar.tsx'

const pendiente = { ...equipoDePrueba, id: 'p1', codigoQr: 'VT-PEND0001', estado: 'pendiente' as const, ultimoServicio: null }
const enCurso = { ...equipoDePrueba, id: 'c1', codigoQr: 'VT-CURS0001' }
const olvidado = { ...equipoDePrueba, id: 'o1', codigoQr: 'VT-OLVI0001', ultimoServicio: { id: 's1', numeroOrden: 1, etapa: 'entrega' as const, fecha: '2026-03-02T15:00:00+00:00' } }

/** Cada lista del panel responde según su filtro, como la API. */
function listas(p: PeticionSimulada): Response {
  if (p.parametros.get('estado') === 'pendiente') return json(pagina([pendiente], 1, 1, 5))
  if (p.parametros.get('atencion') === 'en_curso') return json(pagina([enCurso], 1, 1, 5))
  if (p.parametros.get('atencion') === 'sin_servicio') return json(pagina([olvidado], 8, 1, 5))
  return json(pagina([equipoDePrueba], 1, 1, 20))
}
const comoAdmin = (equipos = listas) => conSesion({ 'GET /api/auth/me': () => json(usuarioAdmin), 'GET /api/equipos': equipos })

describe('panel del técnico', () => {
  it('es su página de inicio y reúne lo que espera por él', async () => {
    const api = comoAdmin()
    const { direccion } = renderizarApp('/')

    expect(await screen.findByRole('heading', { level: 1, name: 'Panel' })).toBeTruthy()
    expect(direccion()).toBe('/panel')

    const revisar = within(await screen.findByRole('region', { name: 'Por revisar 1' }))
    expect(revisar.getByRole('link', { name: 'Revisar registro de VT-PEND0001' }).getAttribute('href')).toBe('/equipos/VT-PEND0001')
    const curso = within(await screen.findByRole('region', { name: 'Servicios en curso 1' }))
    expect(curso.getByText('Etapa 2 de 4, Diagnóstico.')).toBeTruthy()
    expect(curso.getByText(/^(Lleva \d+ días?|Ingresó hoy)\.$/)).toBeTruthy()
    expect(curso.getByRole('link', { name: 'Registrar tratamiento de VT-CURS0001' }).getAttribute('href')).toBe(
      '/equipos/VT-CURS0001/servicio/etapa',
    )
    const sinServicio = within(await screen.findByRole('region', { name: 'Más de seis meses sin servicio 8' }))
    expect(sinServicio.getByText('Último servicio: entregado el 2 de marzo de 2026.')).toBeTruthy()
    expect(sinServicio.getByRole('link', { name: 'Abrir servicio de VT-OLVI0001' }).getAttribute('href')).toBe('/equipos/VT-OLVI0001/servicio')
    expect(sinServicio.getByRole('link', { name: /Ver los 8/ }).getAttribute('href')).toBe('/equipos?atencion=sin_servicio')
    expect(api.contar('GET /api/equipos')).toBe(3)
  })

  it('el relleno es de la acción de cada tarjeta: "Registrar equipo" va con borde, y en la lista de equipos es el principal', async () => {
    comoAdmin()
    const { usuario } = renderizarApp('/panel')
    for (const accion of [/^Revisar registro/, /^Registrar tratamiento/, /^Abrir servicio/]) {
      expect((await screen.findByRole('link', { name: accion })).className).toContain('bg-acento')
    }
    expect(screen.getByRole('link', { name: 'Registrar equipo' }).className).not.toContain('bg-acento')

    await usuario.click(screen.getByRole('link', { name: 'Equipos' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Equipos' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Registrar equipo' }).className).toContain('bg-acento')
  })

  it('una lista que falla no se lleva a las otras', async () => {
    comoAdmin((p) => (p.parametros.get('atencion') === 'en_curso' ? json({ title: 'Error' }, 500) : listas(p)))
    renderizarApp('/panel')

    expect(await screen.findByRole('link', { name: 'Revisar registro de VT-PEND0001' })).toBeTruthy()
    expect(await screen.findByRole('link', { name: 'Abrir servicio de VT-OLVI0001' })).toBeTruthy()
    expect(within(screen.getByRole('region', { name: 'Servicios en curso' })).getByRole('button', { name: 'Volver a intentar' })).toBeTruthy()
  })

  it('sin nada por hacer lo dice en cada lista', async () => {
    comoAdmin(() => json(pagina([], 0, 1, 5)))
    renderizarApp('/panel')

    expect(await screen.findByText('Ningún registro de cliente espera tu revisión.')).toBeTruthy()
    expect(await screen.findByText('No hay servicios abiertos.')).toBeTruthy()
    expect(await screen.findByText(/^Todos los equipos activos tuvieron servicio/)).toBeTruthy()
  })

  it('busca desde el panel y muestra el resultado en la lista', async () => {
    const api = comoAdmin()
    const { usuario, direccion } = renderizarApp('/panel')
    await usuario.type(await screen.findByLabelText('Buscar equipo'), 'trébol 40%{Enter}')

    expect(await screen.findByRole('heading', { level: 1, name: 'Equipos' })).toBeTruthy()
    expect(new URLSearchParams(direccion().split('?')[1]).get('buscar')).toBe('trébol 40%')
    expect(api.peticiones.at(-1)?.parametros.get('buscar')).toBe('trébol 40%')
  })

  it.each(['/panel', '/revision'])('para el cliente %s no existe y no se pide nada', async (ruta) => {
    const api = conSesion()
    renderizarApp(ruta)
    expect(await screen.findByText('Esta página no existe')).toBeTruthy()
    expect(api.contar('GET /api/equipos')).toBe(0)
  })
})
