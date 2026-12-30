// El calendario con el navegador de verdad: dónde aparece, a dónde va el foco, que cumpla AA abierto y que en un celular no exista.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'
import { esperarContenido, revisarTemasYAnchos, seVeEntero } from './revision.js'

test('el calendario se usa entero con el teclado, se ve completo y cumple AA; en un celular sale el del teléfono', async ({ browser }) => {
  test.setTimeout(180_000)
  const { pagina: p } = await sesionDe(browser, 'tecnico', { viewport: { width: 1280, height: 800 } })
  // Deja apagar los ajustes que hace la app cuando la ventana cambia de tamaño. Va antes que los de la app.
  await p.addInitScript(() => window.addEventListener('resize', (e) => window.sinAjustes && e.stopImmediatePropagation(), true))
  await p.goto('/administracion/borrados/nueva')
  await esperarContenido(p)
  const campo = p.getByRole('textbox', { name: 'Día en que llegó' })
  const calendario = p.getByRole('dialog', { name: 'Calendario: Día en que llegó' })

  await campo.fill('5/3/2026')
  await p.keyboard.press('Tab')
  await expect(campo).toHaveValue('5/3/2026')
  await p.keyboard.press('Enter')
  await expect(calendario).toBeVisible()
  await expect(campo).toHaveValue('05/03/2026')
  await expect(p.getByRole('button', { name: 'jueves, 5 de marzo de 2026' })).toBeFocused()

  // El foco no sale del calendario, por más que se avance.
  for (let i = 0; i < 12; i++) {
    await p.keyboard.press('Tab')
    expect(await p.evaluate(() => document.activeElement === document.body || document.activeElement.closest('dialog') !== null)).toBe(true)
  }
  await p.keyboard.press('Escape')
  await expect(calendario).toBeHidden()
  const boton = p.getByRole('button', { name: 'Abrir calendario: Día en que llegó' })
  await expect(boton).toBeFocused()

  // En una ventana baja no cabe debajo del campo: se corre para verse entero.
  for (const alto of [800, 480]) {
    await p.setViewportSize({ width: 1280, height: alto })
    await boton.click()
    for (const que of ['Mes anterior', 'Hoy', 'Cerrar']) await seVeEntero(calendario.getByRole('button', { name: que, exact: true }))
    await calendario.getByRole('button', { name: 'Cerrar' }).click()
  }
  await p.setViewportSize({ width: 1280, height: 800 })

  // Un clic por fuera lo cierra sin cambiar nada.
  await boton.click()
  await p.mouse.click(1200, 20)
  await expect(calendario).toBeHidden()
  await expect(campo).toHaveValue('05/03/2026')

  await boton.click()
  await calendario.getByRole('combobox', { name: 'Año' }).selectOption('2025')
  // Al achicar la ventana no se sale ni un instante: cabe por el estilo, sin que ningún código lo acomode.
  await p.evaluate(() => (window.sinAjustes = true))
  for (const ancho of [1440, 375, 320]) {
    await p.setViewportSize({ width: ancho, height: 800 })
    expect(await calendario.evaluate((el) => {
      const { left, right } = el.getBoundingClientRect()
      return left >= 0 && right <= window.innerWidth
    }), `cabe a ${ancho} px`).toBe(true)
  }
  await p.evaluate(() => (window.sinAjustes = false))
  expect(await revisarTemasYAnchos(p)).toEqual([])
  await calendario.getByRole('button', { name: 'miércoles, 5 de marzo de 2025' }).click()
  await expect(campo).toHaveValue('05/03/2025')

  // Con el dedo, el del teléfono. Se reutiliza la sesión: la API limita los inicios con el mismo correo.
  const celular = await browser.newContext({ hasTouch: true, isMobile: true, viewport: { width: 390, height: 844 }, storageState: await p.context().storageState() })
  const m = await celular.newPage()
  await m.goto('/administracion/borrados/nueva')
  await esperarContenido(m)
  await expect(m.getByLabel('Día en que llegó')).toHaveAttribute('type', 'date')
  await expect(m.getByRole('button', { name: /^Abrir calendario/ })).toHaveCount(0)
  await celular.close()
})
