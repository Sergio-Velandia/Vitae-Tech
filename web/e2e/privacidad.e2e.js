// La autorización de punta a punta: el técnico crea la cuenta de una persona ficticia, ella lee el aviso en su invitación, lo autoriza y
// entra sin que se lo vuelvan a pedir. De paso, la AA de las dos pantallas con el aviso.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'
import { esperarContenido, revisarTemasYAnchos } from './revision.js'

test('una persona invitada autoriza al crear su contraseña y entra', async ({ browser }) => {
  const correo = `persona.${Date.now().toString(36)}@ejemplo.test`
  const { pagina: p, contexto } = await sesionDe(browser, 'tecnico')
  await p.goto('/administracion/usuarios/nuevo')
  await p.getByLabel('Nombre completo').fill('Persona Ficticia')
  await p.getByLabel('Correo', { exact: true }).fill(correo)
  await p.getByRole('button', { name: 'Crear cliente' }).click()
  await expect(p.getByText(/^Marca la casilla si la persona te autorizó/)).toBeVisible()
  await p.getByRole('checkbox', { name: /Trébol/ }).check()
  await p.getByRole('checkbox', { name: /^Esta persona me autorizó/ }).check()
  await p.getByRole('button', { name: 'Crear cliente' }).click()
  await expect(p.getByText(/^Todavía no ha autorizado/)).toBeVisible()

  const respuesta = p.waitForResponse((r) => r.url().endsWith('/invitacion') && r.request().method() === 'POST')
  await p.getByRole('button', { name: /invitación/i }).first().click()
  const { enlace } = await (await respuesta).json()

  const suya = await (await browser.newContext({ viewport: { width: 390, height: 844 } })).newPage()
  await suya.goto(`/invitacion${new URL(enlace).hash}`)
  const casilla = suya.getByRole('checkbox', { name: /^Leí el aviso y autorizo/ })
  await expect(casilla).not.toBeChecked()
  await expect(suya.getByRole('heading', { name: 'Cómo pedir que se borren tus datos' })).toBeVisible()
  expect(await revisarTemasYAnchos(suya)).toEqual([])
  await suya.getByLabel('Contraseña nueva').fill('una frase larga de prueba')
  await suya.getByRole('button', { name: 'Guardar contraseña' }).click()
  await expect(suya.getByText(/^Marca la casilla para autorizar/)).toBeVisible()
  await expect(casilla).toBeFocused()
  await casilla.check()
  await suya.getByRole('button', { name: 'Guardar contraseña' }).click()
  await suya.getByRole('link', { name: 'Iniciar sesión' }).click()
  await suya.getByLabel('Correo').fill(correo)
  await suya.getByLabel('Contraseña', { exact: true }).fill('una frase larga de prueba')
  await suya.getByRole('button', { name: 'Iniciar sesión' }).click()
  await expect(suya.getByRole('heading', { level: 1, name: 'Equipos' })).toBeVisible()

  await p.reload()
  await expect(p.getByText('La persona la dio al crear su contraseña.')).toBeVisible()

  // La misma pantalla al entrar. Su sesión ya autorizó: se cambia solo lo que responde /me.
  await suya.route('**/api/auth/me', async (ruta) => {
    const original = await ruta.fetch()
    await ruta.fulfill({ response: original, json: { ...(await original.json()), autorizacionPendiente: true } })
  })
  await suya.reload()
  await expect(suya.getByRole('heading', { level: 1, name: 'Autoriza el uso de tus datos' })).toBeFocused()
  await esperarContenido(suya)
  expect(await revisarTemasYAnchos(suya)).toEqual([])
  await contexto.close()
})
