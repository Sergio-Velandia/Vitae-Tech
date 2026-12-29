// La autorización de punta a punta: el técnico crea la cuenta de una persona ficticia, ella lee el aviso en su invitación, lo autoriza y
// entra sin que se lo vuelvan a pedir. De paso, la AA de las dos pantallas con el aviso.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'
import { esperarContenido, revisarTemasYAnchos, seVeEntero } from './revision.js'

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
  // Lo plegado también se revisa: cerrado, no se mediría.
  await suya.getByText('Leer el aviso completo').click()
  await suya.getByText('Prefiero no autorizar').click()
  await expect(suya.getByRole('heading', { name: 'Cómo pedir que se borren tus datos' })).toBeVisible()
  expect(await revisarTemasYAnchos(suya)).toEqual([])

  // Una que se adivina no se guarda, y dice por qué.
  await suya.getByLabel('Contraseña nueva').fill('persona ficticia')
  await casilla.check()
  await suya.getByRole('button', { name: 'Guardar contraseña' }).click()
  await expect(suya.getByText(/^Lleva tu nombre/)).toBeVisible()
  await casilla.uncheck()

  // Leer la política desde el pie y volver no pierde el enlace.
  await suya.getByRole('contentinfo').getByRole('link', { name: 'Privacidad' }).click()
  await expect(suya.getByRole('heading', { level: 1, name: 'Privacidad' })).toBeVisible()
  await suya.getByRole('button', { name: 'Volver' }).click()
  await expect(suya.getByLabel('Contraseña nueva')).toBeVisible()

  await suya.getByLabel('Contraseña nueva').fill('una frase larga de prueba')
  await suya.getByRole('button', { name: 'Guardar contraseña' }).click()
  await expect(suya.getByText(/^Marca la casilla para autorizar/)).toBeVisible()
  await expect(casilla).toBeFocused()
  await casilla.check()
  await suya.getByRole('button', { name: 'Guardar contraseña' }).click()
  await suya.getByRole('main').getByRole('link', { name: 'Iniciar sesión' }).click()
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
  // La casilla y el botón, a la vista sin bajar.
  for (const [width, height] of [[1440, 800], [768, 1024], [375, 667]]) {
    await suya.setViewportSize({ width, height })
    await seVeEntero(suya.getByRole('checkbox', { name: /^Leí el aviso y autorizo/ }))
    await seVeEntero(suya.getByRole('button', { name: 'Autorizar y entrar' }))
  }
  expect(await revisarTemasYAnchos(suya)).toEqual([])
  await contexto.close()
})

test('la política: el índice marca la sección que se lee y el borrado siempre está a la vista', async ({ page: p }) => {
  await p.goto('/entrar')
  await p.getByRole('contentinfo').getByRole('link', { name: 'Privacidad' }).click()
  await esperarContenido(p)

  await p.setViewportSize({ width: 1440, height: 800 })
  const indice = p.getByRole('navigation', { name: 'En esta página' })
  const marcada = indice.locator('[aria-current=location]')
  await expect(marcada).toHaveText(/^1\. /)
  // Cada sección se marca cuando su título llega a la parte alta de la pantalla, no cuando ya está saliendo.
  for (const numero of [2, 5, 8]) {
    await p.getByRole('heading', { level: 2, name: new RegExp(`^${numero}\\. `) }).evaluate((t) => window.scrollTo(0, t.getBoundingClientRect().top + window.scrollY - 300))
    await expect(marcada).toHaveText(new RegExp(`^${numero}\\. `))
  }
  await seVeEntero(marcada)
  await seVeEntero(p.getByRole('link', { name: 'Cómo pedirlo' }))
  await indice.getByRole('link', { name: /^3\. / }).click()
  await expect(p.getByRole('heading', { level: 2, name: /^3\. / })).toBeFocused()
  await expect(marcada).toHaveText(/^3\. /)
  // Cada una queda marcada al elegirla, también las cortas y las últimas, que no alcanzan a subir.
  for (const enlace of await indice.getByRole('link').all()) {
    await enlace.click()
    await expect(enlace).toHaveAttribute('aria-current', 'location')
  }

  await p.setViewportSize({ width: 375, height: 667 })
  await p.evaluate(() => window.scrollTo(0, document.body.scrollHeight / 2))
  await seVeEntero(p.getByRole('link', { name: 'Borrar mis datos' }).first())
  await p.locator('summary').filter({ hasText: 'En esta página' }).click()
  expect(await revisarTemasYAnchos(p)).toEqual([])
  await p.setViewportSize({ width: 375, height: 667 })
  await indice.getByRole('link', { name: /^4\. / }).click()
  const titulo = p.getByRole('heading', { level: 2, name: /^4\. / })
  await expect(titulo).toBeFocused()
  await expect(indice).toBeHidden()
  // La barra que se queda arriba no tapa el título.
  await seVeEntero(titulo)

  // Con todo lo que se recorrió, «Volver» sale de la política.
  await p.evaluate(() => window.scrollTo(0, 0))
  await p.getByRole('button', { name: 'Volver' }).click()
  await expect(p).toHaveURL(/\/entrar$/)
})
