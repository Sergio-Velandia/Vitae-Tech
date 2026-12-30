import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import type { Equipo, EventoHistorial } from '../../api/tipos.ts'
import { apiDelEquipo, FICHA, historialSinServicioAbierto } from '../../pruebas/accionesDePrueba.ts'
import { archivo, json, usuarioAdmin, usuarioCliente } from '../../pruebas/apiSimulada.ts'
import { equipoDePrueba, historialDePrueba, ID_EQUIPO, pagina } from '../../pruebas/equiposDePrueba.ts'
import { mirarElPaso, renderizarApp } from '../../pruebas/renderizar.tsx'

const TRASLADOS = `/api/equipos/${ID_EQUIPO}/traslados`
const DESTINO = '0b8a1f7e-0000-4000-8000-0000000000e2'
const empresa = (id: string, nombre: string, activa = true) => ({ id, nombre, tipo: 'empresa', contacto: 'contacto@ejemplo.test', activa, version: 1 })
const EMPRESAS = [
  empresa(equipoDePrueba.empresaId, 'Papelería de Prueba'),
  empresa(DESTINO, 'Veterinaria de Prueba'),
  empresa('0b8a1f7e-0000-4000-8000-0000000000e3', 'Empresa Inactiva', false),
]
const libre: Equipo = {
  ...equipoDePrueba,
  codigoInterno: 'INT-VIEJO',
  ficha: { ...equipoDePrueba.ficha!, antivirus: 'Antivirus viejo', horarioUso: 'De 8 a 5' },
  ultimoServicio: { ...equipoDePrueba.ultimoServicio!, etapa: 'entrega' },
}
const reservado = {
  id: 'e9', fecha: '2026-12-26T15:00:00+00:00', empresaOrigenId: equipoDePrueba.empresaId, empresaOrigenNombre: 'Papelería de Prueba',
  empresaDestinoId: DESTINO, empresaDestinoNombre: 'Veterinaria de Prueba', motivo: 'MOTIVO-RESERVADO',
}
const traslado: EventoHistorial = {
  id: 'e9', tipo: 'traslado', fecha: reservado.fecha, rolAutor: 'admin', motivo: null, queLePasa: null, versionAnterior: null, servicio: null, cambio: null,
  correccion: null, traslado: { diagnostico: 'Enciende y funciona bien.' },
}
const PROPUESTA = 'Componentes cambiados:\n- RAM, 1 de diciembre de 2026\n- Software, 20 de noviembre de 2026'

function api(equipo: Equipo = libre, extra: Parameters<typeof apiDelEquipo>[0]['extra'] = {}, usuario = usuarioAdmin) {
  return apiDelEquipo({
    usuario,
    equipo,
    historial: historialSinServicioAbierto,
    extra: {
      'GET /api/empresas': () => json(pagina(EMPRESAS)),
      [`GET ${TRASLADOS}/componentes-cambiados`]: () =>
        json([
          { clase: 'hardware', campoFicha: 'ram_gb', fecha: '2026-12-01T18:38:00+00:00' },
          { clase: 'software', campoFicha: null, fecha: '2026-11-20T18:38:00+00:00' },
        ]),
      ...extra,
    },
  })
}

const valor = (etiqueta: string | RegExp) => (screen.getByLabelText(etiqueta) as HTMLInputElement).value

async function llenar(usuario: ReturnType<typeof renderizarApp>['usuario']) {
  await usuario.selectOptions(await screen.findByLabelText('Empresa que recibe el equipo'), DESTINO)
  await usuario.type(screen.getByLabelText('Motivo del traslado'), 'Vendieron el equipo.')
  await usuario.click(screen.getByRole('button', { name: 'Siguiente: ficha técnica' }))
  await mirarElPaso()
  await usuario.type(screen.getByLabelText('Uso principal'), 'Recepción')
  await usuario.type(screen.getByLabelText('Asignado a'), 'Área de recepción')
  await usuario.click(screen.getByRole('button', { name: 'Siguiente: más datos' }))
  await mirarElPaso()
  await usuario.click(await screen.findByRole('button', { name: 'Siguiente: cómo se entrega' }))
  await mirarElPaso()
}

describe('trasladar un equipo', () => {
  it('lo de la empresa anterior empieza vacío, propone los componentes, envía todo y ofrece el PDF', async () => {
    const simulada = api(libre, {
      [`POST ${TRASLADOS}`]: () => json(reservado, 201),
      'GET /api/traslados/e9/historial.pdf': () => archivo('%PDF', 'application/pdf', 'historial-VT-PRUE0001-hasta-2026-12-26.pdf'),
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/trasladar`)

    const destino = await screen.findByLabelText('Empresa que recibe el equipo')
    // En el primer paso, porque después ya no hay cómo.
    expect(screen.getByText(/regístralo antes de trasladarlo\. Después no podrás/).closest('[hidden]')).toBeNull()
    expect(screen.getByText('Paso 1 de 4')).toBeTruthy()
    // Ni la que ya lo tiene ni las inactivas.
    expect(within(destino).getAllByRole('option').map((o) => o.textContent)).toEqual(['Elige la empresa', 'Veterinaria de Prueba'])
    for (const vacio of ['Uso principal', 'Asignado a', /^Código interno/, /^Ubicación/, /^Horario de uso/, /^Licencias al día/, /^Antivirus/]) {
      expect(valor(vacio)).toBe('')
    }
    expect([valor('Procesador'), valor('Memoria RAM en GB'), valor(/^Fecha de compra/)]).toEqual(['Procesador de prueba', '16', '15/03/2025'])

    await llenar(usuario)
    const diagnostico = screen.getByLabelText('Cómo se entrega el equipo') as HTMLTextAreaElement
    expect(diagnostico.value.trim()).toBe(PROPUESTA)
    const definitivo = screen.getByText('El traslado no se puede deshacer.')
    expect(definitivo.closest('[hidden]')).toBeNull()
    expect(definitivo.parentElement!.textContent).toContain('pasa a Veterinaria de Prueba')
    expect(definitivo.compareDocumentPosition(screen.getByRole('button', { name: 'Trasladar equipo' })) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    // La lista sola no dice cómo está el equipo.
    await usuario.click(screen.getByRole('button', { name: 'Trasladar equipo' }))
    expect(await screen.findByText(/Escribe también cómo se entrega el equipo/)).toBeTruthy()
    expect(simulada.contar(`POST ${TRASLADOS}`)).toBe(0)

    await usuario.type(diagnostico, 'Enciende y funciona bien.', { initialSelectionStart: 0, initialSelectionEnd: 0 })
    await usuario.click(screen.getByRole('button', { name: 'Trasladar equipo' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))

    const cuerpo = simulada.peticiones.find((p) => p.metodo === 'POST' && p.ruta === TRASLADOS)!.cuerpo as Record<string, unknown>
    expect(cuerpo).toMatchObject({
      versionEquipo: 7, empresaId: DESTINO, motivo: 'Vendieron el equipo.', codigoInterno: null, diagnostico: `Enciende y funciona bien.\n\n${PROPUESTA}`,
      ficha: { procesador: 'Procesador de prueba', ramGb: 16, usoPrincipal: 'Recepción', asignadoA: 'Área de recepción', antivirus: null, licenciasAlDia: null, ubicacion: null, horarioUso: null },
    })
    expect(await screen.findByText(/Trasladaste el equipo a Veterinaria de Prueba/)).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Descargar el PDF para Papelería de Prueba' }))
    await waitFor(() => expect(simulada.contar('GET /api/traslados/e9/historial.pdf')).toBe(1))
  })

  it('sin serial exige el código interno de la empresa nueva', async () => {
    api({ ...libre, serial: null })
    const { usuario } = renderizarApp(`${FICHA}/trasladar`)
    await usuario.selectOptions(await screen.findByLabelText('Empresa que recibe el equipo'), DESTINO)
    await usuario.type(screen.getByLabelText('Motivo del traslado'), 'Vendieron el equipo.')
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: ficha técnica' }))
    expect(await screen.findByText(/no tiene serial: escribe el código/)).toBeTruthy()
    expect(screen.getByText('Paso 1 de 4')).toBeTruthy()
  })

  it('con un servicio sin entregar no se traslada y dice qué hacer, en la ficha y en la página', async () => {
    const simulada = api(equipoDePrueba)
    renderizarApp(`${FICHA}/trasladar`)
    expect(await screen.findByText('Este equipo tiene el servicio N.º 000002 sin entregar. Registra la entrega y después trasládalo.')).toBeTruthy()
    expect(simulada.contar('GET /api/empresas')).toBe(0)

    document.body.innerHTML = ''
    api(equipoDePrueba)
    renderizarApp(FICHA)
    expect(await screen.findByText('Tiene un servicio sin entregar: registra la entrega y después trasládalo.')).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Trasladar el equipo' })).toBeNull()
  })

  it('si abren un servicio mientras escribe, lo dice y conserva lo escrito', async () => {
    let actual: Equipo = libre
    api(libre, {
      [`GET /api/equipos/codigo/${equipoDePrueba.codigoQr}`]: () => json(actual),
      [`POST ${TRASLADOS}`]: () => {
        actual = { ...equipoDePrueba, version: 8 }
        return json({ title: 'El equipo cambió', status: 409, codigo: 'version_desactualizada' }, 409)
      },
    })
    const { usuario } = renderizarApp(`${FICHA}/trasladar`)
    await llenar(usuario)
    await usuario.type(screen.getByLabelText('Cómo se entrega el equipo'), 'Funciona.', { initialSelectionStart: 0, initialSelectionEnd: 0 })
    await usuario.click(screen.getByRole('button', { name: 'Trasladar equipo' }))
    expect(await screen.findByText('Ya no se puede guardar')).toBeTruthy()
    expect(screen.getByText(/servicio N.º 000002 sin entregar/)).toBeTruthy()
    expect(valor('Motivo del traslado')).toBe('Vendieron el equipo.')
  })

  it('sin otra empresa activa, ofrece crearla', async () => {
    api(libre, { 'GET /api/empresas': () => json(pagina([EMPRESAS[0], EMPRESAS[2]])) })
    renderizarApp(`${FICHA}/trasladar`)
    expect((await screen.findByRole('link', { name: 'Crear empresa' })).getAttribute('href')).toBe('/administracion/empresas/nueva')
  })

  it('para el cliente no existe: ni la página ni el enlace', async () => {
    const simulada = api(libre, {}, usuarioCliente)
    renderizarApp(`${FICHA}/trasladar`)
    expect(await screen.findByText('Esta página no existe')).toBeTruthy()
    expect(simulada.peticiones.some((p) => p.ruta.includes('traslados') || p.ruta === '/api/empresas')).toBe(false)

    document.body.innerHTML = ''
    api(libre, {}, usuarioCliente)
    renderizarApp(FICHA)
    await screen.findByText('4 eventos, del más reciente al más antiguo.')
    expect(screen.queryByText('Trasladar a otra empresa')).toBeNull()
  })
})

describe('el traslado en la línea de vida', () => {
  const conTraslado = { [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina([traslado])) }

  it('el cliente ve cómo llegó, sin pedir de dónde ni por qué', async () => {
    const simulada = api(libre, conTraslado, usuarioCliente)
    const { usuario } = renderizarApp(FICHA)
    await usuario.click(await screen.findByRole('button', { name: 'Traslado' }))
    expect(screen.getByText('Enciende y funciona bien.')).toBeTruthy()
    expect(screen.getByText(/cuando estuvo en otra, no se muestra/)).toBeTruthy()
    expect(simulada.peticiones.some((p) => p.ruta.includes('traslados'))).toBe(false)
  })

  it('dice desde cuándo es de su empresa, y la fecha de registro solo al técnico', async () => {
    const llegada = '2026-12-26T15:00:00+00:00'
    api({ ...libre, registradoEn: null, enLaEmpresaDesde: llegada }, conTraslado, usuarioCliente)
    renderizarApp(FICHA)
    const dato = await screen.findByText('En tu empresa desde')
    expect(dato.nextElementSibling!.textContent).toBe('26 de diciembre de 2026')
    expect(screen.queryByText('Registrado el')).toBeNull()

    document.body.innerHTML = ''
    api({ ...libre, enLaEmpresaDesde: llegada }, { ...conTraslado, [`GET ${TRASLADOS}`]: () => json([reservado]) })
    renderizarApp(FICHA)
    expect((await screen.findByText('En esta empresa desde')).nextElementSibling!.textContent).toBe('26 de diciembre de 2026')
    expect(screen.getByText('Registrado el').nextElementSibling!.textContent).toBe('20 de noviembre de 2026')
  })

  it('el técnico ve además el origen, el destino, el motivo y el PDF', async () => {
    api(libre, { ...conTraslado, [`GET ${TRASLADOS}`]: () => json([reservado]) })
    const { usuario } = renderizarApp(FICHA)
    await usuario.click(await screen.findByRole('button', { name: 'Traslado' }))
    const caja = await screen.findByRole('region', { name: 'Solo para el técnico' })
    for (const texto of ['Papelería de Prueba', 'Veterinaria de Prueba', 'MOTIVO-RESERVADO']) expect(within(caja).getByText(texto)).toBeTruthy()
    expect(within(caja).getByRole('button', { name: 'Descargar el PDF para Papelería de Prueba' })).toBeTruthy()
  })

  it('una pieza que pasó a un equipo que hoy es de otra empresa no enlaza a ninguno', async () => {
    const cambio = historialDePrueba.find((e) => e.id === 'e3')!
    const movida = { ...cambio, cambio: { ...cambio.cambio!, equipoCodigo: null, numeroOrden: null, equipoOrigenCodigo: equipoDePrueba.codigoQr } }
    api(libre, { [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina([movida])) }, usuarioCliente)
    const { usuario } = renderizarApp(FICHA)
    await usuario.click(await screen.findByRole('button', { name: 'Pieza que salió de este equipo' }))
    expect(screen.getByText('Memoria RAM, pasó a otro equipo')).toBeTruthy()
    expect(screen.getByText(/Pasó a otro equipo, en un servicio de ese equipo\./)).toBeTruthy()
    expect(document.body.textContent).not.toContain('null')
  })
})
