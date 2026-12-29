// El borrado de datos de punta a punta, con una persona ficticia que tiene cuenta y su nombre escrito en un equipo y en una foto: el
// técnico registra la solicitud, busca, borra y cierra. El historial sigue completo y dice dónde hubo un dato.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'
import { revisarTemasYAnchos } from './revision.js'

test('borrar los datos de una persona no borra el historial', async ({ browser }) => {
  test.setTimeout(120_000)
  const unico = Date.now().toString(36)
  const apellido = `Ficticia${unico}`
  const nombre = `Zoila ${apellido}`
  const { pagina: p } = await sesionDe(browser, 'tecnico')

  await p.goto('/administracion/usuarios/nuevo')
  await p.getByLabel('Nombre completo').fill(nombre)
  await p.getByLabel('Correo', { exact: true }).fill(`${apellido}@ejemplo.test`)
  await p.getByRole('checkbox', { name: /^Esta persona me autorizó/ }).check()
  await p.getByRole('button', { name: 'Crear cliente' }).click()
  await expect(p.getByRole('heading', { level: 1, name: nombre })).toBeVisible()
  const cuenta = p.url()

  await p.goto('/equipos/nuevo')
  await p.getByLabel('Empresa').selectOption({ label: 'Papelería El Trébol (ficticia)' })
  await p.getByLabel('Marca').fill('Marca Ficticia')
  await p.getByLabel('Modelo').fill('Modelo 15')
  await p.getByLabel('Serial').fill(`SN-${unico}`)
  await p.getByLabel('Portátil').check()
  await p.getByRole('button', { name: 'Siguiente: ficha técnica' }).click()
  await p.getByLabel('Procesador').fill('Procesador de prueba')
  await p.getByLabel('Memoria RAM en GB').fill('8')
  await p.getByLabel('Tipo de almacenamiento').selectOption('ssd')
  await p.getByLabel('Almacenamiento en GB').fill('256')
  await p.getByLabel('Sistema operativo').fill('Sistema de prueba')
  await p.getByLabel('Versión del sistema').fill('24H2')
  await p.getByLabel('Uso principal').fill('Facturación')
  await p.getByLabel('Asignado a').fill(nombre)
  await p.getByRole('button', { name: 'Siguiente: más datos' }).click()
  await p.getByLabel('Lo que busca el cliente').fill(`Lo trajo ${nombre.toUpperCase()} porque no enciende.`)
  await p.getByRole('button', { name: 'Registrar equipo' }).click()
  await expect(p).toHaveURL(/\/equipos\/VT-[A-Z0-9]{8}$/)
  const ficha = p.url()
  const codigo = ficha.split('/').at(-1)

  await p.goto(`${ficha}/foto`)
  await p.getByLabel(/^Foto/).setInputFiles({ name: 'foto.png', mimeType: 'image/png', buffer: await p.screenshot() })
  await p.getByRole('button', { name: 'Agregar foto' }).click()
  await expect(p).toHaveURL(ficha)

  await p.goto(cuenta)
  await p.getByRole('link', { name: 'Registrar su solicitud' }).click()
  await p.getByLabel('Cómo llegó').selectOption('Por correo')
  expect(await revisarTemasYAnchos(p)).toEqual([])
  await p.getByRole('button', { name: 'Registrar solicitud' }).click()
  await expect(p.getByText('Registraste la solicitud. Ahora busca los datos.')).toBeVisible()
  const solicitud = p.url()

  // Los dos textos lo tienen: uno en mayúsculas.
  await p.getByLabel('Dato que se va a borrar').fill(nombre)
  await p.getByRole('button', { name: 'Buscar', exact: true }).click()
  await expect(p.getByText('Está en 2 textos.')).toBeVisible()

  // Cerrarla ahora dejaría todo como estaba: avisa y no la cierra.
  await p.getByRole('button', { name: 'Cerrar la solicitud' }).click()
  await expect(p.getByText('Con esta solicitud no has borrado nada.')).toBeVisible()
  await expect(p.getByText(`«${nombre}» sigue en 2 textos que no marcaste.`)).toBeVisible()
  await expect(p.getByRole('checkbox', { name: 'Revisé y quiero cerrarla sin borrar nada.' })).toBeFocused()
  expect(await revisarTemasYAnchos(p)).toEqual([])
  await p.getByRole('button', { name: 'Marcar todos' }).click()
  await p.getByLabel('Código del equipo').fill(codigo)
  await p.getByRole('button', { name: 'Ver sus archivos' }).click()
  await p.getByRole('button', { name: 'Ver imagen' }).click()
  await p.getByRole('button', { name: 'Borrar este archivo' }).click()
  await expect(p.getByRole('img', { name: 'Foto actual del equipo' })).toBeVisible()
  expect(await revisarTemasYAnchos(p)).toEqual([])

  await p.getByRole('checkbox', { name: /^Revisé cómo queda cada texto/ }).check()
  await p.getByRole('button', { name: 'Borrar el dato en 2 textos' }).click()
  await expect(p.getByText(/^Ese dato no está en ningún texto/)).toBeVisible()
  await p.getByRole('checkbox', { name: /^Se borra completo/ }).check()
  await p.getByRole('button', { name: 'Borrar el archivo' }).click()
  await expect(p.getByText('Ya se borró: en su lugar hay una imagen que lo dice.')).toBeVisible()
  await p.getByRole('checkbox', { name: /borrar esta cuenta no se puede deshacer/ }).check()
  await p.getByRole('button', { name: 'Borrar la cuenta' }).click()
  await expect(p.getByText('Sus datos ya se borraron y no puede entrar.')).toBeVisible()
  await expect(p.getByRole('region', { name: 'Constancia' }).getByRole('listitem')).toHaveCount(4)
  await p.getByRole('button', { name: 'Cerrar la solicitud' }).click()
  await expect(p.getByText(/^Cerrada el /)).toBeVisible()
  // Lo cerrado no se edita.
  await expect(p.getByRole('main').locator('input, select, textarea, form')).toHaveCount(0)
  expect(await revisarTemasYAnchos(p)).toEqual([])

  // En la ficha, en la cuenta y en la solicitud ya no está; el equipo y su servicio siguen.
  await p.setViewportSize({ width: 390, height: 844 })
  await p.goto(ficha)
  await p.getByRole('button', { name: 'Ficha técnica, etiqueta y foto' }).click()
  await expect(p.getByRole('img', { name: 'La foto se borró porque tenía datos personales.' })).toBeVisible()
  await expect(p.getByText('Lo trajo [dato personal borrado] porque no enciende.')).toBeVisible()
  for (const donde of [ficha, cuenta, solicitud, '/administracion/usuarios', '/administracion/borrados']) {
    await p.goto(donde)
    await expect(p.getByRole('heading', { level: 1 })).toBeVisible()
    await p.waitForLoadState('networkidle')
    expect((await p.locator('body').textContent()).toLowerCase(), donde).not.toContain(apellido.toLowerCase())
  }
})
