import { act, screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { json, sinContenido, sinSesion } from '../pruebas/apiSimulada.ts'
import { renderizarApp } from '../pruebas/renderizar.tsx'

const TOKEN = 'q8Zr4Yt0a1B2c3D4e5F6g7H8i9J0kLmN'

describe('crear la contraseña con una invitación', () => {
  it('lee el token del enlace y lo quita de la dirección', async () => {
    sinSesion()
    const { direccion } = renderizarApp(`/invitacion#token=${TOKEN}`)

    expect(await screen.findByLabelText('Contraseña nueva')).toBeTruthy()
    await waitFor(() => expect(direccion()).toBe('/invitacion'))
  })

  it('guarda la contraseña con el token y ofrece iniciar sesión', async () => {
    const api = sinSesion({ 'POST /api/invitaciones/aceptar': sinContenido })
    const { usuario } = renderizarApp(`/invitacion#token=${TOKEN}`)

    await usuario.type(await screen.findByLabelText('Contraseña nueva'), 'una frase larga de prueba')
    await usuario.click(screen.getByRole('button', { name: 'Guardar contraseña' }))

    expect(await screen.findByRole('heading', { name: 'Contraseña guardada' })).toBeTruthy()
    expect(within(screen.getByRole('main')).getByRole('link', { name: 'Iniciar sesión' }).getAttribute('href')).toBe('/entrar')
    const aceptar = api.peticiones.find((p) => p.ruta === '/api/invitaciones/aceptar')
    expect(aceptar?.cuerpo).toEqual({ token: TOKEN, contrasena: 'una frase larga de prueba', versionAviso: null, acepto: false })
  })

  it('con un enlace cortado abierto, pegar el completo en la misma pestaña funciona sin recargar', async () => {
    const api = sinSesion({ 'POST /api/invitaciones/aceptar': sinContenido })
    const { usuario, direccion, enrutador } = renderizarApp('/invitacion#token=')
    expect(await screen.findByRole('heading', { name: 'Este enlace no está completo' })).toBeTruthy()

    await act(() => enrutador.navigate(`/invitacion#token=${TOKEN}`))
    await usuario.type(await screen.findByLabelText('Contraseña nueva'), 'una frase larga de prueba')
    await usuario.click(screen.getByRole('button', { name: 'Guardar contraseña' }))
    expect(await screen.findByRole('heading', { name: 'Contraseña guardada' })).toBeTruthy()
    expect(api.peticiones.find((p) => p.ruta === '/api/invitaciones/aceptar')?.cuerpo).toMatchObject({ token: TOKEN })
    expect(direccion()).toBe('/invitacion')
  })

  it('una contraseña corta no se envía y dice cuántos caracteres faltan', async () => {
    const api = sinSesion()
    const { usuario } = renderizarApp(`/invitacion#token=${TOKEN}`)

    await usuario.type(await screen.findByLabelText('Contraseña nueva'), 'corta')
    await usuario.click(screen.getByRole('button', { name: 'Guardar contraseña' }))

    expect(screen.getByText('Te faltan 7 caracteres: la contraseña debe tener al menos 12.')).toBeTruthy()
    expect(document.activeElement).toBe(screen.getByLabelText('Contraseña nueva'))
    expect(api.contar('POST /api/invitaciones/aceptar')).toBe(0)
  })

  it.each([
    ['tranquilo1234', /^Lleva una secuencia/],
    ['me gusta vitae mucho', /^Lleva el nombre de esta aplicación/],
    ['zapatozapatozapato', /^Repite lo mismo varias veces/],
  ])('«%s» no se envía y dice por qué', async (contrasena, motivo) => {
    const api = sinSesion()
    const { usuario } = renderizarApp(`/invitacion#token=${TOKEN}`)
    await usuario.type(await screen.findByLabelText('Contraseña nueva'), contrasena)
    // Lo dice apenas llega al mínimo, sin esperar a que se envíe.
    expect(screen.getByText(motivo)).toBeTruthy()
    expect(screen.getByText('Fácil de adivinar: así no se puede guardar.')).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Guardar contraseña' }))
    expect(api.contar('POST /api/invitaciones/aceptar')).toBe(0)
  })

  it('si lleva el nombre de la persona, lo dice la API y queda en el campo', async () => {
    sinSesion({ 'POST /api/invitaciones/aceptar': () => json({ status: 400, errors: { Contrasena: ['Lleva tu nombre.'] } }, 400) })
    const { usuario } = renderizarApp(`/invitacion#token=${TOKEN}`)
    const campo = await screen.findByLabelText('Contraseña nueva')
    await usuario.type(campo, 'una frase larga de prueba')
    await usuario.click(screen.getByRole('button', { name: 'Guardar contraseña' }))
    expect(await screen.findByText('Lleva tu nombre.')).toBeTruthy()
    // La barra no la llama buena, y el porqué sigue ahí al salir del campo.
    expect(screen.getByText('Fácil de adivinar: así no se puede guardar.')).toBeTruthy()
    expect(document.activeElement).toBe(campo)
    await usuario.tab()
    expect(screen.getByText('Lleva tu nombre.')).toBeTruthy()
  })

  it('un enlace vencido o ya usado muestra el mensaje de la API y lleva a iniciar sesión', async () => {
    sinSesion({
      'POST /api/invitaciones/aceptar': () =>
        json({ status: 400, errors: { Token: ['El enlace de invitación no es válido o ya venció. Pide al técnico un enlace nuevo.'] } }, 400),
    })
    const { usuario } = renderizarApp(`/invitacion#token=${TOKEN}`)

    await usuario.type(await screen.findByLabelText('Contraseña nueva'), 'una frase larga de prueba')
    await usuario.click(screen.getByRole('button', { name: 'Guardar contraseña' }))

    expect(await screen.findByRole('heading', { name: 'Este enlace ya no sirve' })).toBeTruthy()
    expect(screen.getByText(/Pide al técnico un enlace nuevo/)).toBeTruthy()
  })

  it.each(['/invitacion', '/invitacion#token=', '/invitacion#token=<script>'])('sin un token válido (%s) explica qué hacer', async (ruta) => {
    sinSesion()
    renderizarApp(ruta)

    expect(await screen.findByRole('heading', { name: 'Este enlace no está completo' })).toBeTruthy()
    expect(screen.queryByLabelText('Contraseña nueva')).toBeNull()
  })
})
