// RF-07 y RF-08 de punta a punta: la clienta registra con lo que sabe, sin el serial, y el técnico completa lo demás.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'

test('la clienta registra sin serial ni ficha, y el técnico los completa al confirmar', async ({ browser }) => {
  const problema = 'No prende desde ayer y huele a quemado.'
  const { pagina: laura } = await sesionDe(browser, 'laura')
  await laura.getByRole('link', { name: 'Registrar equipo' }).click()
  await laura.getByLabel('Empresa').selectOption({ label: 'Papelería El Trébol (ficticia)' })
  await laura.getByLabel('Portátil').check()
  await laura.getByLabel('Marca').fill('Marca Ficticia')
  await laura.getByLabel('Modelo').fill('Modelo sin serial')
  await laura.getByLabel('Qué le pasa al equipo').fill(problema)
  await laura.getByRole('button', { name: 'Registrar equipo' }).click()
  await expect(laura.getByText(/Queda pendiente hasta que el técnico complete sus datos/)).toBeVisible()
  const ficha = new URL(laura.url()).pathname

  const { pagina: p } = await sesionDe(browser, 'tecnico')
  await p.goto(ficha)
  await expect(p.getByText(problema).first()).toBeVisible()
  await p.getByRole('link', { name: 'Completar los datos y confirmar' }).click()
  await p.getByLabel('Serial').fill(`SN-${Date.now().toString(36).toUpperCase()}`)
  await p.getByRole('button', { name: 'Siguiente: ficha técnica' }).click()
  await p.getByLabel('Procesador').fill('Procesador de prueba')
  await p.getByLabel('Memoria RAM en GB').fill('8')
  await p.getByLabel('Tipo de almacenamiento').selectOption('ssd')
  await p.getByLabel('Almacenamiento en GB').fill('256')
  await p.getByLabel('Sistema operativo').fill('Sistema de prueba')
  await p.getByLabel('Versión del sistema').fill('24H2')
  await p.getByLabel('Uso principal').fill('Caja')
  await p.getByLabel('Asignado a').fill('Caja')
  await p.getByRole('button', { name: 'Siguiente: más datos' }).click()
  await expect(p.getByText('Paso 3 de 4')).toBeVisible()
  await p.waitForTimeout(700) // el margen contra el toque doble
  await p.getByRole('button', { name: 'Siguiente: confirmar' }).click()
  await expect(p.getByLabel('Lo que busca el cliente')).toHaveValue(problema)
  await p.waitForTimeout(700)
  await p.getByRole('button', { name: 'Confirmar equipo' }).click()
  await expect(p.getByText(/Completaste los datos y confirmaste el equipo/)).toBeVisible()

  await laura.reload()
  await expect(laura.getByText('Procesador de prueba').first()).toBeAttached()
  await laura.getByRole('button', { name: 'Confirmación' }).click()
  await expect(laura.getByText(/completó la ficha técnica y activó el equipo/)).toBeVisible()
})
