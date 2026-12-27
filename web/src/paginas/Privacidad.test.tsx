import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Privacidad } from '../api/tipos.ts'
import { conSesion, json, simularApi, sinContenido, sinSesion, usuarioCliente } from '../pruebas/apiSimulada.ts'
import { renderizarApp } from '../pruebas/renderizar.tsx'

const TOKEN = 'q8Zr4Yt0a1B2c3D4e5F6g7H8i9J0kLmN'
const textos = (version = 1): Privacidad => ({
  version,
  publicadoEn: '2026-12-26T15:00:00+00:00',
  aviso: `> Borrador del aviso.\n\nAviso corto número ${version}.\n\n- Tu nombre\n- Tu correo`,
  politica: `## 1. Quién responde\n\nTexto de la política ${version}.\n\n<b>no es HTML</b>`,
  responsable: 'Técnico de Prueba',
  correo: 'privacidad@ejemplo.test',
  telefono: '000 000 0000',
})
const pendiente = { ...usuarioCliente, autorizacionPendiente: true }
const sinAutorizar = () => json({ title: 'Falta tu autorización', status: 403, codigo: 'autorizacion_pendiente' }, 403)
const casilla = () => screen.findByRole<HTMLInputElement>('checkbox', { name: /^Leí el aviso y autorizo a Técnico de Prueba/ })

/** Lo que tiene que saber quien no autoriza o no tiene cuenta. */
function diceComoPedirElBorrado() {
  const seccion = within(screen.getByRole('region', { name: 'Cómo pedir que se borren tus datos' }))
  expect(seccion.getByText('privacidad@ejemplo.test')).toBeTruthy()
  expect(seccion.getByText('que pides borrar tus datos personales de Vitae Tech;')).toBeTruthy()
  expect(seccion.getByText(/en máximo 15 días hábiles/)).toBeTruthy()
  expect(seccion.getByRole('link', { name: 'Escribir el correo' }).getAttribute('href')).toMatch(/^mailto:privacidad@ejemplo\.test\?subject=/)
}

describe('la autorización al entrar', () => {
  it('se pide antes de mostrar nada, sin marcar, y al darla sigue a donde iba', async () => {
    let autorizo = false
    const api = conSesion({
      'GET /api/auth/me': () => json(autorizo ? usuarioCliente : pendiente),
      'GET /api/privacidad': () => json(textos(3)),
      'POST /api/privacidad/autorizacion': () => {
        autorizo = true
        return sinContenido()
      },
    })
    const { usuario, direccion } = renderizarApp('/equipos?buscar=dell')

    expect((await casilla()).checked).toBe(false)
    expect(document.activeElement).toBe(screen.getByRole('heading', { level: 1, name: 'Autoriza el uso de tus datos' }))
    expect(screen.getByText('Aviso corto número 3.')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Leer la política completa' }).getAttribute('href')).toBe('/privacidad')
    expect(screen.queryByRole('navigation')).toBeNull()
    expect(screen.getByRole('button', { name: 'Cerrar sesión' })).toBeTruthy()
    diceComoPedirElBorrado()
    expect(api.contar('GET /api/equipos')).toBe(0)

    await usuario.click(screen.getByRole('button', { name: 'Autorizar y continuar' }))
    expect(screen.getByText(/^Marca la casilla para autorizar/)).toBeTruthy()
    expect(document.activeElement).toBe(await casilla())
    expect(api.contar('POST /api/privacidad/autorizacion')).toBe(0)

    await usuario.click(await casilla())
    await usuario.click(screen.getByRole('button', { name: 'Autorizar y continuar' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Equipos' })).toBeTruthy()
    expect(direccion()).toBe('/equipos?buscar=dell')
    expect(api.peticiones.find((p) => p.ruta === '/api/privacidad/autorizacion')?.cuerpo).toEqual({ versionAviso: 3, acepto: true })
  })

  it('si el aviso cambia a mitad de uso, la pantalla lo pide', async () => {
    conSesion({ 'GET /api/equipos': sinAutorizar, 'GET /api/privacidad': () => json(textos()) })
    renderizarApp('/equipos')
    expect(await casilla()).toBeTruthy()
  })

  it('si el aviso cambia mientras se lee, muestra el nuevo y desmarca la casilla', async () => {
    let version = 1
    conSesion({
      'GET /api/auth/me': () => json(pendiente),
      'GET /api/privacidad': () => json(textos(version)),
      'POST /api/privacidad/autorizacion': () => {
        version = 2
        return json({ title: 'El aviso cambió', status: 409, codigo: 'aviso_cambio' }, 409)
      },
    })
    const { usuario } = renderizarApp('/equipos')
    await usuario.click(await casilla())
    await usuario.click(screen.getByRole('button', { name: 'Autorizar y continuar' }))
    expect(await screen.findByText('Aviso corto número 2.')).toBeTruthy()
    expect((await casilla()).checked).toBe(false)
    expect(screen.getByText(/^El aviso cambió mientras lo leías/)).toBeTruthy()
  })
})

describe('la política', () => {
  it('se lee sin sesión, con cómo pedir el borrado y sin interpretar HTML', async () => {
    sinSesion({ 'GET /api/privacidad': () => json(textos()) })
    renderizarApp('/privacidad')
    expect(await screen.findByText('Texto de la política 1.')).toBeTruthy()
    expect(screen.getByRole('heading', { level: 3, name: '1. Quién responde' })).toBeTruthy()
    expect(screen.getByText('<b>no es HTML</b>')).toBeTruthy()
    expect(screen.getByText('Versión 1, publicada el 26 de diciembre de 2026.')).toBeTruthy()
    diceComoPedirElBorrado()
    expect(within(screen.getByRole('contentinfo')).getByRole('link', { name: 'Privacidad' }).getAttribute('aria-current')).toBe('page')
  })

  it('con ?version= pide esa versión y muestra también su aviso', async () => {
    const api = sinSesion({ 'GET /api/privacidad': () => json(textos(1)) })
    renderizarApp('/privacidad?version=1')
    expect(await screen.findByText('Aviso corto número 1.')).toBeTruthy()
    expect(api.peticiones.find((p) => p.ruta === '/api/privacidad')?.parametros.get('version')).toBe('1')
  })

  it('una versión que no existe lo dice', async () => {
    sinSesion({ 'GET /api/privacidad': () => json({ status: 404 }, 404) })
    renderizarApp('/privacidad?version=99')
    expect(await screen.findByText('Esa versión no existe')).toBeTruthy()
  })
})

describe('la autorización en la invitación', () => {
  const conAviso = (extra = {}) =>
    simularApi({
      'POST /api/auth/refresh': () => json({ status: 401 }, 401),
      'POST /api/invitaciones/consulta': () => json({ pideAutorizacion: true }),
      'GET /api/privacidad': () => json(textos(4)),
      'POST /api/invitaciones/aceptar': sinContenido,
      ...extra,
    })

  it('sin la casilla no guarda la contraseña; con ella envía la versión leída', async () => {
    const api = conAviso()
    const { usuario } = renderizarApp(`/invitacion#token=${TOKEN}`)
    expect((await casilla()).checked).toBe(false)
    diceComoPedirElBorrado()
    await usuario.type(screen.getByLabelText('Contraseña nueva'), 'una frase larga de prueba')
    await usuario.click(screen.getByRole('button', { name: 'Guardar contraseña' }))
    expect(document.activeElement).toBe(await casilla())
    expect(api.contar('POST /api/invitaciones/aceptar')).toBe(0)

    await usuario.click(await casilla())
    await usuario.click(screen.getByRole('button', { name: 'Guardar contraseña' }))
    expect(await screen.findByRole('heading', { name: 'Contraseña guardada' })).toBeTruthy()
    expect(api.peticiones.find((p) => p.ruta === '/api/invitaciones/aceptar')?.cuerpo).toEqual({
      token: TOKEN, contrasena: 'una frase larga de prueba', versionAviso: 4, acepto: true,
    })
  })

  it('un enlace vencido se dice al abrirlo, antes de escribir nada', async () => {
    conAviso({ 'POST /api/invitaciones/consulta': () => json({ status: 400, errors: { Token: ['El enlace ya venció.'] } }, 400) })
    renderizarApp(`/invitacion#token=${TOKEN}`)
    expect(await screen.findByRole('heading', { name: 'Este enlace ya no sirve' })).toBeTruthy()
    await waitFor(() => expect(screen.queryByLabelText('Contraseña nueva')).toBeNull())
  })
})
