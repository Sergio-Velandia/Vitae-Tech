// Los formularios por pasos, en un celular: al avanzar se ve el título del paso; al volver, el punto donde se estaba. El foco va con
// la vista, para quien usa teclado o lector de pantalla.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'

const PAUSA = 600 // la del toque doble
const pie = (p) => p.getByRole('button', { name: /^Siguiente: / })
const altura = (p) => p.evaluate(() => Math.round(window.scrollY))
const visible = (locator) => expect(locator).toBeInViewport({ ratio: 1 })

/** Avanza un paso, vuelve y avanza otra vez. Se llega al botón bajando, como con el dedo. */
async function irYVolver(p, conTeclado) {
  const paso = await p.getByText(/^Paso \d de \d$/).innerText()
  await p.evaluate(() => window.scrollTo(0, document.body.scrollHeight))
  const boton = pie(p)
  const nombre = await boton.innerText()
  const antes = await altura(p)
  const avanzar = async () => {
    if (conTeclado) {
      await boton.focus()
      await p.keyboard.press('Enter')
    } else await boton.tap()
    await expect(p.getByText(paso, { exact: true })).toHaveCount(0)
    const titulo = p.locator('form h2')
    await visible(titulo)
    await visible(p.getByText(/^Paso \d de \d$/))
    await expect(titulo).toBeFocused()
    await p.waitForTimeout(PAUSA)
  }
  await avanzar()
  await p.getByRole('button', { name: 'Paso anterior' }).click()
  await expect(p.getByText(paso, { exact: true })).toHaveCount(1)
  expect(await altura(p), `la altura al volver a "${paso}"`).toBe(antes)
  await expect(p.getByRole('button', { name: nombre })).toBeFocused()
  await visible(p.getByRole('button', { name: nombre }))
  await p.waitForTimeout(PAUSA)
  await avanzar()
}

test('al avanzar se ve el título y al volver se está donde se estaba, en todos los formularios por pasos', async ({ browser }) => {
  const { pagina: p } = await sesionDe(browser, 'tecnico', { hasTouch: true, viewport: { width: 375, height: 667 } })

  await test.step('registrar un equipo', async () => {
    await p.goto('/equipos/nuevo')
    await p.getByLabel('Empresa').selectOption({ label: 'Papelería El Trébol (ficticia)' })
    await p.getByLabel('Portátil').check()
    await p.getByLabel('Marca').fill('Marca')
    await p.getByLabel('Modelo').fill('Modelo')
    await p.getByLabel('Serial').fill('SN-PASOS')
    await irYVolver(p)
  })
  await test.step('corregir los datos: tres pasos seguidos, también con teclado', async () => {
    await p.goto('/equipos/VT-TREB0002/corregir')
    await expect(p.getByLabel('Marca')).toHaveValue(/./)
    await p.getByLabel('Marca').fill('Marca corregida')
    await irYVolver(p)
    await irYVolver(p, true)
    await irYVolver(p)
    // Desde el tercero, dos veces atrás: cada paso recuerda lo suyo.
    await p.getByRole('button', { name: 'Paso anterior' }).click()
    await visible(pie(p))
    await p.waitForTimeout(PAUSA)
    await p.getByRole('button', { name: 'Paso anterior' }).click()
    await visible(pie(p))
  })
  await test.step('Enter dentro de un campo: al volver, el foco está en ese campo', async () => {
    await p.goto('/equipos/VT-PATI0001/corregir')
    await expect(p.getByLabel('Marca')).toHaveValue(/./)
    await p.getByLabel('Marca').press('Enter')
    await expect(p.locator('form h2')).toBeFocused()
    await p.waitForTimeout(PAUSA)
    await p.getByRole('button', { name: 'Paso anterior' }).click()
    await expect(p.getByLabel('Marca')).toBeFocused()
  })
  await test.step('revisar y confirmar', async () => {
    await p.goto('/equipos/VT-TREB0003/confirmar/ajustar')
    await expect(p.getByLabel('Marca')).toHaveValue(/./)
    if (await p.getByLabel('Serial').inputValue() === '') await p.getByLabel('Serial').fill('SN-CONFIRMAR')
    await irYVolver(p)
  })
  await test.step('corregir una etapa y un cambio', async () => {
    await p.goto('/equipos/VT-TREB0001')
    await p.getByRole('button', { name: 'Servicio N.º 000001' }).click()
    const etapa = await p.getByRole('link', { name: 'Corregir Diagnóstico' }).first().getAttribute('href')
    await p.getByRole('button', { name: 'Cambio de componente' }).click()
    const cambio = await p.getByRole('link', { name: 'Corregir este cambio' }).getAttribute('href')
    for (const [ruta, campo] of [[etapa, 'Diagnóstico'], [cambio, 'Componente']]) {
      await p.goto(ruta)
      await p.getByLabel(campo, { exact: true }).fill('Texto corregido para la prueba')
      await irYVolver(p)
    }
  })
  await test.step('trasladar, con el aviso de que no se puede deshacer antes del botón', async () => {
    await p.goto('/equipos/VT-TREB0002/trasladar')
    await p.getByLabel('Empresa que recibe el equipo').selectOption({ label: 'Andrés Rojas, persona natural (ficticia)' })
    await p.getByLabel('Motivo del traslado').fill('Vendieron el equipo.')
    await irYVolver(p)
    await p.getByLabel('Uso principal').fill('Ventas')
    await p.getByLabel('Asignado a').fill('Mostrador')
    await irYVolver(p)
    await irYVolver(p)
    const aviso = p.getByText('El traslado no se puede deshacer.')
    const boton = p.getByRole('button', { name: 'Trasladar equipo' })
    expect((await aviso.boundingBox()).y).toBeLessThan((await boton.boundingBox()).y)
  })
})
