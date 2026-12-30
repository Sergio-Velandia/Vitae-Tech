import { cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { json, usuarioAdmin, usuarioCliente } from '../../pruebas/apiSimulada.ts'
import { apiDelEquipo, errorDeValidacion, FICHA } from '../../pruebas/accionesDePrueba.ts'
import { equipoDePrueba, historialDePrueba, ID_EQUIPO } from '../../pruebas/equiposDePrueba.ts'
import { mirarElPaso, renderizarApp } from '../../pruebas/renderizar.tsx'

type Api = ReturnType<typeof apiDelEquipo>
const enviado = (api: Api, ruta: string) => api.peticiones.find((p) => p.metodo === 'POST' && p.ruta === ruta)?.cuerpo
const CORRECCIONES = `/api/equipos/${ID_EQUIPO}/correcciones`
const servicioEntregado = historialDePrueba.find((e) => e.id === 'e2')!.servicio!
/** Los pasos ocultos del formulario también están en el DOM: solo cuenta lo que se ve. */
const visibles = (texto: RegExp) => screen.queryAllByText(texto).filter((el) => !el.closest('[hidden]'))
const pendiente = { ...equipoDePrueba, estado: 'pendiente' as const }

function apiConCorreccion(extra: Parameters<typeof apiDelEquipo>[0]['extra'] = {}, usuario = usuarioAdmin) {
  return apiDelEquipo({
    usuario,
    extra: {
      'GET /api/servicios/e2': () => json(servicioEntregado),
      [`POST ${CORRECCIONES}`]: () => json({}, 201),
      ...extra,
    },
  })
}

describe('enlaces para corregir', () => {
  it('el técnico corrige los datos, cada etapa registrada y cada cambio; el cliente no ve ninguno', async () => {
    apiConCorreccion()
    const { usuario } = renderizarApp(FICHA)
    expect((await screen.findByRole('link', { name: 'Corregir datos del equipo' })).getAttribute('href')).toBe(`${FICHA}/corregir`)
    await screen.findByText('5 eventos, del más reciente al más antiguo.')
    await usuario.click(screen.getByRole('button', { name: 'Servicio N.º 000001' }))
    const entregado = screen.getByRole('list', { name: 'Etapas del servicio N.º 000001' })
    expect(within(entregado).getAllByRole('link').map((a) => a.textContent)).toEqual([
      'Corregir Ingreso', 'Corregir Diagnóstico', 'Corregir Tratamiento', 'Corregir Entrega',
    ])
    expect(within(entregado).getByRole('link', { name: 'Corregir Diagnóstico' }).getAttribute('href')).toBe(
      `${FICHA}/servicios/e2/etapas/diagnostico/corregir`,
    )
    // Del servicio en curso solo se corrigen las etapas ya registradas: Ingreso y Diagnóstico.
    const enCurso = screen.getByRole('list', { name: 'Etapas del servicio N.º 000002' })
    expect(within(enCurso).getAllByRole('link').map((a) => a.textContent)).toEqual(['Corregir Ingreso', 'Corregir Diagnóstico'])
    await usuario.click(screen.getByRole('button', { name: 'Cambio de componente' }))
    expect(screen.getByRole('link', { name: 'Corregir este cambio' }).getAttribute('href')).toBe(`${FICHA}/cambios/e3/corregir`)

    document.body.innerHTML = ''
    apiConCorreccion({}, usuarioCliente)
    const cliente = renderizarApp(FICHA)
    await screen.findByText('5 eventos, del más reciente al más antiguo.')
    for (const evento of ['Servicio N.º 000001', 'Cambio de componente', 'Corrección']) {
      await cliente.usuario.click(screen.getByRole('button', { name: evento }))
    }
    expect(screen.queryByRole('link', { name: /Corregir/ })).toBeNull()
  })

  it.each(['corregir', 'confirmar/ajustar', 'servicios/e2/etapas/diagnostico/corregir', 'cambios/e3/corregir'])(
    'el cliente no puede abrir /%s',
    async (ruta) => {
      const api = apiConCorreccion({}, usuarioCliente)
      renderizarApp(`${FICHA}/${ruta}`)
      expect(await screen.findByText('Esta página no existe')).toBeTruthy()
      expect(api.contar('GET /api/servicios/e2')).toBe(0)
    },
  )
})

describe('corregir una etapa', () => {
  it('muestra solo lo que cambia, resaltado, pide el motivo y envía la etapa completa', async () => {
    const api = apiConCorreccion()
    const { usuario, direccion } = renderizarApp(`${FICHA}/servicios/e2/etapas/diagnostico/corregir`)
    const diagnostico = (await screen.findByLabelText('Diagnóstico')) as HTMLTextAreaElement
    expect(diagnostico.value).toBe('Le falta memoria RAM.')

    // Sin cambios no se avanza.
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: revisa la corrección' }))
    await mirarElPaso()
    await waitFor(() => expect(visibles(/No cambiaste nada/)).toHaveLength(1))
    expect(screen.getByText('Paso 1 de 2')).toBeTruthy()

    await usuario.clear(diagnostico)
    await usuario.type(diagnostico, 'Le falta memoria RAM y limpieza.')
    // A medio escribir no se rompe nada; una fecha que no existe se dice en su campo.
    fireEvent.change(screen.getByLabelText('Fecha'), { target: { value: '31/11/2026' } })
    fireEvent.change(screen.getByLabelText('Hora'), { target: { value: '15:00' } })
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: revisa la corrección' }))
    expect(await screen.findByText('Esa fecha no existe. Revisa el día, el mes y el año.')).toBeTruthy()
    fireEvent.change(screen.getByLabelText('Fecha'), { target: { value: '30/11/2026' } })
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: revisa la corrección' }))
    await mirarElPaso()

    const revision = await screen.findByRole('region', { name: 'Lo que cambia' })
    expect(within(revision).getAllByRole('term').map((t) => t.textContent)).toEqual(['Diagnóstico', 'Fecha'])
    expect([...revision.querySelectorAll('del')].map((d) => d.textContent)).toContain('[quitado: RAM.]')
    expect([...revision.querySelectorAll('ins')].map((d) => d.textContent)).toContain('[agregado: RAM y limpieza.]')

    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))
    expect(await screen.findByText('Escribe por qué corriges: el cliente lo ve en la línea de vida.')).toBeTruthy()
    await usuario.type(screen.getByLabelText('Motivo de la corrección'), 'Faltaba anotar la limpieza.')
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))

    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, CORRECCIONES)).toEqual({
      versionEquipo: equipoDePrueba.version,
      motivo: 'Faltaba anotar la limpieza.',
      etapa: {
        servicioId: 'e2',
        etapa: 'diagnostico',
        diagnostico: 'Le falta memoria RAM y limpieza.',
        solucionPropuesta: 'Ampliar la RAM.',
        observacion: null,
        fecha: '2026-11-30T20:00:00.000Z',
      },
    })
    expect(await screen.findByText('Guardaste la corrección. El cliente ve el motivo y lo que cambió.')).toBeTruthy()
  })

  it('en el Tratamiento, el motivo de la corrección y el "por qué se hizo" no se confunden', async () => {
    const api = apiConCorreccion({
      [`POST ${CORRECCIONES}`]: () =>
        errorDeValidacion({
          Motivo: ['El motivo de la corrección no puede ser ese.'],
          'Etapa.Motivo': ['El porqué debe tener entre 5 y 4000 caracteres.'],
        }),
    })
    const { usuario } = renderizarApp(`${FICHA}/servicios/e2/etapas/tratamiento/corregir`)
    const porQue = await screen.findByLabelText('Por qué se hizo')
    await usuario.type(porQue, ' Y no se calienta.')
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: revisa la corrección' }))
    await mirarElPaso()
    await usuario.type(await screen.findByLabelText('Motivo de la corrección'), 'Faltaba un dato.')
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))

    // El error del porqué lleva de vuelta al paso 1, junto a su campo.
    expect(await screen.findByText('Paso 1 de 2')).toBeTruthy()
    expect(screen.getByText('El porqué debe tener entre 5 y 4000 caracteres.')).toBeTruthy()
    expect(porQue.getAttribute('aria-invalid')).toBe('true')
    expect(screen.getByLabelText('Motivo de la corrección').getAttribute('aria-invalid')).toBe('true')
    expect(screen.getByText('El motivo de la corrección no puede ser ese.')).toBeTruthy()
    // Cada motivo va en su lugar, solo con los campos del Tratamiento, y la fecha sin tocar viaja vacía: se conserva.
    expect(enviado(api, CORRECCIONES)).toEqual({
      versionEquipo: equipoDePrueba.version,
      motivo: 'Faltaba un dato.',
      etapa: {
        servicioId: 'e2',
        etapa: 'tratamiento',
        loQueSeHizo: 'Se instaló un módulo de RAM.',
        motivo: 'Con más RAM deja de congelarse. Y no se calienta.',
        observacion: null,
        fecha: null,
      },
    })
  })
})

describe('corregir un cambio de componente', () => {
  it('envía el componente, lo que había y lo que quedó', async () => {
    const api = apiConCorreccion()
    const { usuario, direccion } = renderizarApp(`${FICHA}/cambios/e3/corregir`)
    const despues = await screen.findByLabelText('Lo que quedó')
    await usuario.clear(despues)
    await usuario.type(despues, '16 GB DDR4')
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: revisa la corrección' }))
    await mirarElPaso()
    const revision = await screen.findByRole('region', { name: 'Lo que cambia' })
    expect(within(revision).getAllByRole('term').map((t) => t.textContent)).toEqual(['Lo que quedó'])
    await usuario.type(screen.getByLabelText('Motivo de la corrección'), 'Faltaba el tipo de memoria.')
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))

    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, CORRECCIONES)).toEqual({
      versionEquipo: equipoDePrueba.version,
      motivo: 'Faltaba el tipo de memoria.',
      cambio: { cambioId: 'e3', componente: 'Memoria RAM', antes: '8 GB', despues: '16 GB DDR4' },
    })
  })
})

describe('corregir los datos del equipo', () => {
  it('envía solo la parte que cambia y un error de la API lleva a su paso', async () => {
    let intentos = 0
    const api = apiConCorreccion({
      [`POST ${CORRECCIONES}`]: () =>
        ++intentos === 1 ? errorDeValidacion({ 'Equipo.Identificacion.Marca': ['Parece una contraseña: quítala.'] }) : json({}, 201),
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/corregir`)
    const marca = await screen.findByLabelText('Marca')
    await usuario.clear(marca)
    await usuario.type(marca, 'Marca Corregida')
    for (const siguiente of ['ficha técnica', 'más datos', 'revisa la corrección']) {
      await usuario.click(screen.getByRole('button', { name: `Siguiente: ${siguiente}` }))
      await mirarElPaso()
    }
    const revision = await screen.findByRole('region', { name: 'Lo que cambia' })
    expect(within(revision).getAllByRole('term').map((t) => t.textContent)).toEqual(['Marca'])
    await usuario.type(screen.getByLabelText('Motivo de la corrección'), 'La marca estaba mal escrita.')
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))

    expect(await screen.findByText('Paso 1 de 4')).toBeTruthy()
    expect(screen.getByText('Parece una contraseña: quítala.')).toBeTruthy()
    for (const siguiente of ['ficha técnica', 'más datos', 'revisa la corrección']) {
      await usuario.click(screen.getByRole('button', { name: `Siguiente: ${siguiente}` }))
      await mirarElPaso()
    }
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, CORRECCIONES)).toEqual({
      versionEquipo: equipoDePrueba.version,
      motivo: 'La marca estaba mal escrita.',
      equipo: {
        identificacion: { tipo: 'portatil', marca: 'Marca Corregida', modelo: 'Modelo X1', serial: 'SN-PRUE-0001', codigoInterno: null },
        ficha: null,
      },
    })
  })

  it('un equipo pendiente se ajusta al confirmarlo, no se corrige', async () => {
    apiDelEquipo({ usuario: usuarioAdmin, equipo: pendiente })
    renderizarApp(`${FICHA}/corregir`)
    expect(await screen.findByText('Un equipo pendiente no se corrige: ajusta sus datos al confirmarlo.')).toBeTruthy()
  })
})

describe('ajustar y confirmar', () => {
  it('completa lo que el cliente no sabía y propone lo que contó', async () => {
    const delCliente = { ...pendiente, serial: null, ficha: null, queLePasa: 'No prende desde ayer.' }
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      equipo: delCliente,
      extra: { [`POST /api/equipos/${ID_EQUIPO}/confirmacion`]: () => json(equipoDePrueba) },
    })
    const { usuario, direccion } = renderizarApp(FICHA)
    const revisar = await screen.findByRole('region', { name: 'Por revisar' })
    expect(within(revisar).getByText('No prende desde ayer.')).toBeTruthy()
    // Sin la ficha completa no se ofrece confirmar directo.
    expect(within(revisar).queryByRole('link', { name: 'Confirmar equipo' })).toBeNull()
    await usuario.click(within(revisar).getByRole('link', { name: 'Completar los datos y confirmar' }))

    // No avanza sin el serial o un código interno.
    await usuario.click(await screen.findByRole('button', { name: 'Siguiente: ficha técnica' }))
    expect(await screen.findByText(/Escribe el serial o, si el equipo no tiene uno visible/)).toBeTruthy()
    await usuario.type(screen.getByLabelText('Serial'), 'SN-HALLADO-01')
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: ficha técnica' }))
    await mirarElPaso()
    // Tampoco sin la ficha.
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: más datos' }))
    expect(await screen.findByText('Escribe el procesador.')).toBeTruthy()
    for (const [campo, valor] of [
      ['Procesador', 'Procesador de prueba'],
      ['Memoria RAM en GB', '8'],
      ['Almacenamiento en GB', '256'],
      ['Sistema operativo', 'Sistema de prueba'],
      ['Versión del sistema', '24H2'],
      ['Uso principal', 'Caja'],
      ['Asignado a', 'Caja'],
    ] as const) {
      fireEvent.change(screen.getByLabelText(campo), { target: { value: valor } })
    }
    await usuario.selectOptions(screen.getByLabelText('Tipo de almacenamiento'), 'ssd')
    for (const siguiente of ['más datos', 'confirmar']) {
      await usuario.click(screen.getByRole('button', { name: `Siguiente: ${siguiente}` }))
      await mirarElPaso()
    }
    expect((screen.getByLabelText('Lo que busca el cliente') as HTMLTextAreaElement).value).toBe('No prende desde ayer.')
    await usuario.click(screen.getByRole('button', { name: 'Confirmar equipo' }))

    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, `/api/equipos/${ID_EQUIPO}/confirmacion`)).toMatchObject({
      loQueBuscaCliente: 'No prende desde ayer.',
      identificacion: { serial: 'SN-HALLADO-01' },
      ficha: { procesador: 'Procesador de prueba', ramGb: 8, almacenamientoTipo: 'ssd', almacenamientoGb: 256 },
    })
  })

  it('la confirmación directa no se abre si faltan datos, y si no faltan propone lo que contó el cliente', async () => {
    apiDelEquipo({ usuario: usuarioAdmin, equipo: { ...pendiente, ficha: null } })
    renderizarApp(`${FICHA}/confirmar`)
    expect(await screen.findByText(/A este equipo le faltan datos/)).toBeTruthy()
    expect(screen.queryByLabelText('Lo que busca el cliente')).toBeNull()
    cleanup()

    apiDelEquipo({ usuario: usuarioAdmin, equipo: { ...pendiente, queLePasa: 'No prende desde ayer.' } })
    renderizarApp(`${FICHA}/confirmar`)
    expect(((await screen.findByLabelText('Lo que busca el cliente')) as HTMLTextAreaElement).value).toBe('No prende desde ayer.')
  })

  it('confirma con la identificación ajustada y muestra lo que se ajusta', async () => {
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      equipo: pendiente,
      extra: { [`POST /api/equipos/${ID_EQUIPO}/confirmacion`]: () => json(equipoDePrueba) },
    })
    const { usuario, direccion } = renderizarApp(FICHA)
    await usuario.click(await screen.findByRole('link', { name: 'Ajustar los datos y confirmar' }))
    const modelo = await screen.findByLabelText('Modelo')
    await usuario.clear(modelo)
    await usuario.type(modelo, 'Modelo X1 Pro')
    for (const siguiente of ['ficha técnica', 'más datos', 'confirmar']) {
      await usuario.click(screen.getByRole('button', { name: `Siguiente: ${siguiente}` }))
      await mirarElPaso()
    }
    const ajustes = await screen.findByRole('region', { name: 'Lo que ajustas' })
    expect(within(ajustes).getAllByRole('term').map((t) => t.textContent)).toEqual(['Modelo'])
    await usuario.type(screen.getByLabelText('Lo que busca el cliente'), 'Revisar la batería.')
    await usuario.click(screen.getByRole('button', { name: 'Confirmar equipo' }))

    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, `/api/equipos/${ID_EQUIPO}/confirmacion`)).toEqual({
      versionEquipo: equipoDePrueba.version,
      loQueBuscaCliente: 'Revisar la batería.',
      identificacion: { tipo: 'portatil', marca: 'Marca Ficticia', modelo: 'Modelo X1 Pro', serial: 'SN-PRUE-0001', codigoInterno: null },
    })
  })
})

describe('corregir un registro de cuando el equipo era de otra empresa', () => {
  const AVISO = /Este registro es de cuando el equipo era de Papelería Anterior\. El PDF para esa empresa no incluirá la corrección/
  const pasoDe = (id: string, nombre: string, fecha: string) => ({
    id: `t-${fecha}`, fecha, empresaOrigenId: id, empresaOrigenNombre: nombre, empresaDestinoId: 'otra', empresaDestinoNombre: 'Otra', motivo: 'Vendido.',
  })
  const TRASLADOS = `GET /api/equipos/${ID_EQUIPO}/traslados`
  const seFue = pasoDe('empresa-anterior', 'Papelería Anterior', '2026-12-20T15:00:00+00:00')

  it.each([
    ['servicios/e2/etapas/diagnostico/corregir', 'Diagnóstico'],
    ['cambios/e3/corregir', 'Componente'],
  ])('/%s avisa que el PDF de esa empresa no la incluirá, y no dice que el cliente la ve', async (ruta, campo) => {
    apiConCorreccion({ [TRASLADOS]: () => json([seFue]) })
    const { usuario, direccion } = renderizarApp(`${FICHA}/${ruta}`)
    expect(await screen.findByText(AVISO)).toBeTruthy()
    await usuario.type(await screen.findByLabelText(campo), ' Corregido.')
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: revisa la corrección' }))
    await mirarElPaso()
    expect(await screen.findByText('Por qué corriges. Solo lo ves tú.')).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))
    expect(await screen.findByText('Escribe por qué corriges.')).toBeTruthy()
    await usuario.type(screen.getByLabelText('Motivo de la corrección'), 'Estaba mal escrito.')
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(await screen.findByText('Guardaste la corrección. Solo la ves tú: Papelería Anterior ya no ve el equipo y su PDF no la incluye.')).toBeTruthy()
  })

  it.each([
    ['el registro es posterior al traslado', [pasoDe('empresa-anterior', 'Papelería Anterior', '2020-01-01T15:00:00+00:00')]],
    ['el equipo volvió a esa empresa', [pasoDe('otra', 'Otra', '2026-12-22T15:00:00+00:00'), pasoDe(equipoDePrueba.empresaId, 'Papelería Anterior', '2026-12-20T15:00:00+00:00')]],
  ])('no avisa si %s', async (_, traslados) => {
    const api = apiConCorreccion({ [TRASLADOS]: () => json(traslados) })
    renderizarApp(`${FICHA}/servicios/e2/etapas/diagnostico/corregir`)
    await screen.findByLabelText('Diagnóstico')
    await waitFor(() => expect(api.contar(TRASLADOS)).toBe(1))
    await screen.findByText('Por qué corriges. El cliente lo ve junto a lo que cambió.')
    expect(screen.queryByText(AVISO)).toBeNull()
  })

  it('si no se pudo saber, lo dice y deja corregir', async () => {
    apiConCorreccion({ [TRASLADOS]: () => json({ title: 'Error', status: 500 }, 500) })
    renderizarApp(`${FICHA}/cambios/e3/corregir`)
    expect(await screen.findByText(/No se pudo comprobar de qué empresa era el equipo entonces/)).toBeTruthy()
    expect(screen.getByLabelText('Componente')).toBeTruthy()
  })
})
