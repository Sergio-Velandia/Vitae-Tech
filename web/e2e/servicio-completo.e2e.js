// Criterio de salida 2 de la Fase 4: un servicio completo desde la app, con cambio de componente, evidencia y orden, y
// lo que ven después el cliente dueño y otro cliente. En el ancho de un celular, que es como trabaja el técnico.
// Al final, el criterio de salida 2 de la Fase 5: el mismo equipo se traslada a la empresa del otro cliente. Va aquí y no aparte porque
// necesita un equipo con historial y las mismas tres sesiones, y la API limita los inicios de sesión.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'
import { revisarTodo } from './revision.js'

test('un servicio completo, de la recepción a la entrega, y el traslado del equipo a otra empresa', async ({ browser }) => {
  const { pagina: p } = await sesionDe(browser, 'tecnico')
  const serial = `SN-${Date.now().toString(36).toUpperCase()}`
  let codigo
  let laura
  let andres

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
    laura = pagina
    await pagina.goto(`/equipos/${codigo}`)
    await expect(pagina.getByText('Memoria RAM: 8 GB pasó a 16 GB')).toBeVisible()
    await expect(pagina.getByText(/^Entregado el /).first()).toBeVisible()
    await pagina.getByRole('button', { name: 'Ficha técnica, etiqueta y foto' }).click()
    await expect(pagina.getByRole('region', { name: 'Ficha técnica' }).getByText('16 GB')).toBeVisible()
    await pagina.getByRole('button', { name: /^Servicio N\.º/ }).click()
    await pagina.getByRole('button', { name: 'Ver imagen' }).click()
    await expect(pagina.getByRole('img', { name: 'Informe de la batería' })).toBeVisible()
    const texto = await pagina.locator('body').innerText()
    for (const interno of ['180.000', 'Nota interna', 'Parte interna']) expect(texto).not.toContain(interno)
    expect(pedidas.filter((ruta) => ruta.includes('/interno'))).toEqual([])
  })

  await test.step('para un cliente de otra empresa, el equipo no existe', async () => {
    const { pagina } = await sesionDe(browser, 'andres')
    andres = pagina
    await pagina.goto(`/equipos/${codigo}`)
    await expect(pagina.getByRole('heading', { name: 'Equipo no encontrado' })).toBeVisible()
  })

  await test.step('el técnico traslada el equipo a la empresa de ese cliente', async () => {
    test.info().setTimeout(180_000)
    await p.getByRole('link', { name: 'Trasladar el equipo' }).click()
    await expect(p.getByText(/regístralo antes de trasladarlo/)).toBeVisible()
    await p.getByLabel('Empresa que recibe el equipo').selectOption({ label: 'Andrés Rojas, persona natural (ficticia)' })
    await p.getByLabel('Motivo del traslado').fill('MOTIVO-RESERVADO de la prueba.')
    await p.getByRole('button', { name: 'Siguiente: ficha técnica' }).click()
    // Lo de El Trébol no pasa solo.
    await expect(p.getByLabel('Asignado a')).toHaveValue('')
    await p.getByLabel('Uso principal').fill('Recepción del taller')
    await p.getByLabel('Asignado a').fill('Recepción')
    await p.getByRole('button', { name: 'Siguiente: más datos' }).click()
    // Se escribe algo antes de seguir: la app frena un segundo "Siguiente" inmediato, que sería un toque doble.
    await expect(p.getByLabel('Ubicación')).toHaveValue('')
    await p.getByLabel('Ubicación').fill('Taller')
    await p.getByRole('button', { name: 'Siguiente: cómo se entrega' }).click()
    const diagnostico = p.getByLabel('Cómo se entrega el equipo')
    await expect(diagnostico).toHaveValue(/Componentes cambiados:\n- RAM, \d+ de [a-z]+ de \d{4}$/)
    await diagnostico.fill(`Enciende y funciona bien.${await diagnostico.inputValue()}`)
    expect(await revisarTodo(p)).toEqual([])
    await p.getByRole('button', { name: 'Trasladar equipo' }).click()
    await expect(p.getByText(/Trasladaste el equipo a Andrés Rojas/)).toBeVisible()
    await p.getByRole('button', { name: 'Traslado' }).click()
    await expect(p.getByRole('region', { name: 'Solo para el técnico' })).toBeVisible()
    expect(await revisarTodo(p)).toEqual([])

    const respuesta = p.waitForResponse((r) => r.url().includes('/api/traslados/'))
    await p.getByRole('button', { name: 'Descargar el PDF para Papelería El Trébol (ficticia)' }).first().click()
    expect((await (await respuesta).body()).subarray(0, 5).toString()).toBe('%PDF-')

    // Corregir algo de antes del traslado: avisa que el PDF de esa empresa no lo incluirá.
    await p.getByRole('button', { name: 'Cambio de componente' }).click()
    await p.getByRole('link', { name: 'Corregir este cambio' }).click()
    await expect(p.getByText(/cuando el equipo era de Papelería El Trébol \(ficticia\)\. El PDF para esa empresa no incluirá la corrección/)).toBeVisible()
    expect(await revisarTodo(p)).toEqual([])
  })

  await test.step('el cliente nuevo ve cómo llegó y nada de lo anterior; la clienta anterior ya no lo ve', async () => {
    await andres.goto(`/equipos/${codigo}`)
    await andres.getByRole('button', { name: 'Traslado' }).click()
    await expect(andres.getByText('1 evento.')).toBeVisible()
    await expect(andres.getByText(/Enciende y funciona bien\./)).toBeVisible()
    const texto = await andres.locator('body').innerText()
    for (const ajeno of ['Trébol', 'MOTIVO-RESERVADO', 'Facturación', 'Caja', 'batería', 'Servicio N.º']) expect(texto).not.toContain(ajeno)

    await laura.goto(`/equipos/${codigo}`)
    await expect(laura.getByRole('heading', { name: 'Equipo no encontrado' })).toBeVisible()
  })
})
