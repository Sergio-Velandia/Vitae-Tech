// Editar con una pantalla vieja: el mismo equipo abierto en dos pestañas. La segunda que guarda se entera de lo que cambió, no lo
// pisa y no pierde lo que escribió.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'
import { revisarTemasYAnchos } from './revision.js'

const MARGEN = 700 // el del toque doble

async function registrar(p) {
  await p.getByRole('link', { name: 'Registrar equipo' }).click()
  await p.getByLabel('Empresa').selectOption({ label: 'Papelería El Trébol (ficticia)' })
  await p.getByLabel('Portátil').check()
  await p.getByLabel('Marca').fill('Marca Ficticia')
  await p.getByLabel('Modelo').fill('Modelo de dos pestañas')
  await p.getByLabel('Serial').fill(`SN-${Date.now().toString(36).toUpperCase()}`)
  await p.getByRole('button', { name: 'Siguiente: ficha técnica' }).click()
  await p.getByLabel('Procesador').fill('Procesador de prueba')
  await p.getByLabel('Memoria RAM en GB').fill('8')
  await p.getByLabel('Tipo de almacenamiento').selectOption('ssd')
  await p.getByLabel('Almacenamiento en GB').fill('256')
  await p.getByLabel('Sistema operativo').fill('Sistema de prueba')
  await p.getByLabel('Versión del sistema').fill('24H2')
  await p.getByLabel('Uso principal').fill('Facturación')
  await p.getByLabel('Asignado a').fill('Caja')
  await p.getByRole('button', { name: 'Siguiente: más datos' }).click()
  await p.waitForTimeout(MARGEN)
  await p.getByRole('button', { name: 'Registrar equipo' }).click()
  await p.waitForURL(/\/equipos\/VT-/)
  return new URL(p.url()).pathname
}

async function siguiente(p, nombre) {
  await p.getByRole('button', { name: nombre }).click()
  await p.waitForTimeout(MARGEN)
}

async function terminar(p, motivo) {
  await siguiente(p, 'Siguiente: revisa la corrección')
  await p.getByLabel('Motivo de la corrección').fill(motivo)
  await p.getByRole('button', { name: 'Guardar corrección' }).click()
}

test('dos pestañas corrigen el mismo equipo y ninguna pisa a la otra', async ({ browser }) => {
  const { pagina: primera, contexto } = await sesionDe(browser, 'tecnico')
  const ficha = await registrar(primera)
  const segunda = await contexto.newPage()
  for (const p of [primera, segunda]) {
    await p.goto(`${ficha}/corregir`)
    await expect(p.getByLabel('Marca')).toHaveValue('Marca Ficticia')
  }

  // La segunda empieza a escribir y la primera guarda antes.
  await segunda.getByLabel('Marca').fill('Marca Corregida')
  await siguiente(primera, 'Siguiente: ficha técnica')
  await primera.getByLabel('Memoria RAM en GB').fill('16')
  await siguiente(primera, 'Siguiente: más datos')
  await terminar(primera, 'La memoria estaba mal anotada.')
  await expect(primera.getByText(/Guardaste la corrección/)).toBeVisible()

  await siguiente(segunda, 'Siguiente: ficha técnica')
  await siguiente(segunda, 'Siguiente: más datos')
  await terminar(segunda, 'La marca estaba mal escrita.')
  const aviso = segunda.getByRole('region', { name: 'Los datos cambiaron mientras escribías' })
  await expect(aviso).toBeFocused()
  await expect(aviso).toContainText(/RAM.*Cuando abriste: .*8.*GB.*Ahora: .*16.*GB/)
  await expect(segunda.getByLabel('Motivo de la corrección')).toHaveValue('La marca estaba mal escrita.')
  expect(await revisarTemasYAnchos(segunda)).toEqual([])

  await segunda.getByRole('button', { name: 'Guardar corrección' }).click()
  await expect(segunda.getByText(/Guardaste la corrección/)).toBeVisible()
  // Quedan las dos correcciones: la marca de la segunda y la memoria de la primera.
  await segunda.goto(`${ficha}/corregir`)
  await expect(segunda.getByLabel('Marca')).toHaveValue('Marca Corregida')
  await siguiente(segunda, 'Siguiente: ficha técnica')
  await expect(segunda.getByLabel('Memoria RAM en GB')).toHaveValue('16')
})
