// La app se descarga por partes. Si una ya no está en el servidor (se publicó otra versión con la pestaña abierta), se ofrece recargar y
// lo que se estaba escribiendo no se pierde.
import { expect, test } from '@playwright/test'
import { revisarTemasYAnchos } from './revision.js'
import { sesionDe } from './personas.js'

const PARTES_DEL_TECNICO = /\/assets\/modulo-[^/]+\.js$/

test('una parte que no se puede descargar ofrece recargar y conserva el borrador; el cliente no descarga las del técnico', async ({ browser }) => {
  const { pagina: p } = await sesionDe(browser, 'tecnico')
  await p.goto('/equipos/nuevo')
  await p.getByLabel('Marca').fill('Marca a medias')
  await p.route(PARTES_DEL_TECNICO, (ruta) => ruta.fulfill({ status: 404 }))

  await p.getByRole('link', { name: 'Administración' }).click()
  await expect(p.getByRole('heading', { level: 1, name: 'No se pudo abrir esta página' })).toBeVisible()
  expect(await revisarTemasYAnchos(p)).toEqual([])

  await p.unroute(PARTES_DEL_TECNICO)
  await p.getByRole('button', { name: 'Recargar la página' }).click()
  await expect(p.getByRole('heading', { level: 1, name: 'Empresas' })).toBeVisible()
  await p.goto('/equipos/nuevo')
  await expect(p.getByLabel('Marca')).toHaveValue('Marca a medias')

  const laura = await sesionDe(browser, 'laura')
  await laura.pagina.goto('/equipos/nuevo')
  await expect(laura.pagina.getByLabel('Marca')).toBeVisible()
  expect(laura.pedidas.filter((r) => PARTES_DEL_TECNICO.test(r))).toEqual([])
})
