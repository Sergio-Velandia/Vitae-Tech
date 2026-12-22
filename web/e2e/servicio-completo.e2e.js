// Criterio de salida 2 de la Fase 4: un servicio completo desde la app, con cambio de componente, evidencia y orden, y
// lo que ven después el cliente dueño y otro cliente. En el ancho de un celular, que es como trabaja el técnico.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'

test('un servicio completo: ingreso, diagnóstico, tratamiento, evidencia, orden y entrega', async ({ browser }) => {
  const { pagina: p } = await sesionDe(browser, 'tecnico')
  const serial = `SN-${Date.now().toString(36).toUpperCase()}`
  let codigo

  await test.step('recibe el equipo y abre su servicio en Ingreso', async () => {
    await p.getByRole('link', { name: 'Registrar equipo' }).click()
    await p.getByLabel('Empresa').selectOption({ label: 'Papelería El Trébol (ficticia)' })
    await p.getByLabel('Portátil').check()
    await p.getByLabel('Marca').fill('Marca Ficticia')
    await p.getByLabel('Modelo').fill('Modelo 14')
    await p.getByLabel('Serial').fill(serial)
    // Con toque doble a propósito: el segundo no puede devolver el paso ni enviar nada.
    await p.getByRole('button', { name: 'Siguiente: ficha técnica' }).dblclick()
    await expect(p.getByText('Paso 2 de 3')).toBeVisible()
    await p.getByLabel('Procesador').fill('Procesador de prueba')
    await p.getByLabel('Memoria RAM en GB').fill('8')
    await p.getByLabel('Tipo de almacenamiento').selectOption('ssd')
    await p.getByLabel('Almacenamiento en GB').fill('256')
    await p.getByLabel('Sistema operativo').fill('Sistema de prueba')
    await p.getByLabel('Versión del sistema').fill('24H2')
    await p.getByLabel('Uso principal').fill('Facturación')
    await p.getByLabel('Asignado a').fill('Caja')
    await p.getByRole('button', { name: 'Siguiente: más datos' }).click()
    await p.getByLabel('Lo que busca el cliente').fill('La batería dura menos de una hora y el equipo se congela.')
    await p.getByRole('button', { name: 'Registrar equipo' }).click()
    await expect(p.getByText(/Su primer servicio quedó abierto en Ingreso/)).toBeVisible()
    codigo = decodeURIComponent(new URL(p.url()).pathname.split('/').at(-1))
    expect(codigo).toMatch(/^VT-[A-Z0-9]{8}$/)
  })

  await test.step('registra el diagnóstico', async () => {
    await p.getByRole('link', { name: 'Registrar diagnóstico' }).click()
    await p.getByLabel('Diagnóstico').fill('La batería conserva el 41 % de su capacidad y falta memoria.')
    await p.getByLabel('Solución propuesta').fill('Reemplazar la batería y ampliar la memoria.')
    await p.getByRole('button', { name: 'Registrar diagnóstico' }).click()
    await expect(p.getByText(/Registraste el diagnóstico/)).toBeVisible()
  })

  await test.step('registra el tratamiento con un cambio de componente que actualiza la ficha', async () => {
    await p.getByRole('link', { name: 'Registrar tratamiento' }).click()
    await p.getByLabel('Lo que se hizo').fill('Se reemplazó la batería y se amplió la memoria.')
    await p.getByLabel('Por qué se hizo').fill('La batería estaba agotada y la memoria no alcanzaba.')
    await p.getByRole('button', { name: 'Agregar cambio de componente' }).click()
    const cambio = p.getByRole('region', { name: 'Cambio 1' })
    await cambio.getByLabel('Componente').fill('Memoria RAM')
    await cambio.getByLabel('Lo que había').fill('8 GB')
    await cambio.getByLabel('Lo que quedó').fill('16 GB')
    await cambio.getByRole('button', { name: /^Más datos/ }).click()
    await cambio.getByLabel(/Actualizar la ficha/).selectOption('ram_gb')
    await cambio.getByLabel(/en la ficha$/).fill('16')
    await p.getByRole('button', { name: 'Registrar tratamiento' }).click()
    await expect(p.getByText(/Registraste el tratamiento con un cambio de componente/)).toBeVisible()
  })

  await test.step('agrega una evidencia', async () => {
    await p.getByRole('link', { name: 'Agregar evidencia' }).click()
    await p.getByLabel('Captura').check()
    await p.getByLabel(/^Descripción/).fill('Informe de la batería')
    // Una captura real de esta misma página: así no hay archivos de prueba en el repositorio.
    await p.getByLabel('Archivo').setInputFiles({ name: 'informe.png', mimeType: 'image/png', buffer: await p.screenshot() })
    await p.getByRole('button', { name: 'Subir evidencia' }).click()
    await expect(p.getByText(/Agregaste la evidencia/)).toBeVisible()
  })

  await test.step('guarda la parte interna, que solo ve el técnico', async () => {
    await p.getByRole('link', { name: 'Agregar parte interna' }).first().click()
    await p.getByLabel(/Precio en pesos/).fill('180.000')
    await p.getByLabel(/^Notas/).fill('Nota interna de la prueba.')
    await p.getByRole('button', { name: 'Guardar parte interna' }).click()
    await expect(p.getByText('Guardaste la parte interna. Solo la ves tú.')).toBeVisible()
  })

  await test.step('imprime la orden en PDF', async () => {
    const respuesta = p.waitForResponse((r) => r.url().includes('/orden.pdf'))
    await p.getByRole('button', { name: 'Imprimir orden' }).click()
    await p.getByRole('button', { name: 'Solo la del cliente' }).click()
    const orden = await respuesta
    expect(orden.status()).toBe(200)
    expect(orden.headers()['content-type']).toContain('application/pdf')
    expect((await orden.body()).subarray(0, 5).toString()).toBe('%PDF-')
  })

  await test.step('entrega el equipo', async () => {
    await p.getByRole('link', { name: 'Registrar entrega' }).click()
    await p.getByRole('button', { name: 'Registrar entrega' }).click()
    await expect(p.getByText(/Registraste la entrega/)).toBeVisible()
    await expect(p.getByRole('link', { name: 'Abrir servicio' })).toBeVisible()
  })

  await test.step('la clienta dueña lo ve completo y sin la parte interna', async () => {
    const { pagina, pedidas } = await sesionDe(browser, 'laura')
    await pagina.goto(`/equipos/${codigo}`)
    await expect(pagina.getByRole('heading', { name: 'Memoria RAM' }).or(pagina.getByText(/^Memoria RAM \(hardware\)/))).toBeVisible()
    await expect(pagina.getByText(/^Entregado el /)).toBeVisible()
    await pagina.getByRole('button', { name: 'Ficha técnica, etiqueta y foto' }).click()
    await expect(pagina.getByRole('region', { name: 'Ficha técnica' }).getByText('16 GB')).toBeVisible()
    await pagina.getByRole('button', { name: 'Ver etapas y evidencias' }).click()
    await pagina.getByRole('button', { name: 'Ver imagen' }).click()
    await expect(pagina.getByRole('img', { name: 'Informe de la batería' })).toBeVisible()
    const texto = await pagina.locator('body').innerText()
    for (const interno of ['180.000', 'Nota interna', 'Parte interna']) expect(texto).not.toContain(interno)
    expect(pedidas.filter((ruta) => ruta.includes('/interno'))).toEqual([])
  })

  await test.step('para un cliente de otra empresa, el equipo no existe', async () => {
    const { pagina } = await sesionDe(browser, 'andres')
    await pagina.goto(`/equipos/${codigo}`)
    await expect(pagina.getByRole('heading', { name: 'Equipo no encontrado' })).toBeVisible()
  })
})
