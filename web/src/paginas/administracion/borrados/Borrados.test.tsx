import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { ArchivoDeEquipo, Coincidencia, SolicitudConConstancia, SolicitudDeBorrado, UsuarioAdministrado } from '../../../api/tipos.ts'
import { conSesion, json, sinContenido, usuarioAdmin, usuarioCliente, type PeticionSimulada } from '../../../pruebas/apiSimulada.ts'
import { renderizarApp } from '../../../pruebas/renderizar.tsx'

type Manejador = (peticion: PeticionSimulada) => Response | Promise<Response>

const DATO = 'Zoila Ficticia'
const RUTA = '/api/supresiones/so-1'
const solicitud: SolicitudDeBorrado = {
  id: 'so-1',
  usuarioId: null,
  usuarioNombre: null,
  cuentaBorrada: false,
  solicitadaEn: '2026-12-28',
  limite: '2099-01-18',
  medio: 'correo',
  atendidaEn: null,
  borrados: 0,
}
const cuenta: UsuarioAdministrado = {
  id: 'us-1',
  nombre: DATO,
  correo: 'zoila@ejemplo.test',
  rol: 'cliente',
  activo: true,
  datosBorradosEn: null,
  version: 5,
  empresaIds: [],
  tieneContrasena: true,
  autorizaciones: [],
}
const texto = (cambios: Partial<Coincidencia> = {}): Coincidencia => ({
  tabla: 'etapa_servicio',
  registroId: 'et-1',
  campo: 'diagnostico',
  lugar: 'Diagnóstico',
  antes: `Lo trajo ${DATO} ayer.`,
  despues: 'Lo trajo [dato personal borrado] ayer.',
  equipoCodigo: 'VT-PRUEBA01',
  equipo: 'Marca Modelo',
  tipoEvento: 'servicio',
  fecha: '2026-12-01T19:00:00+00:00',
  empresa: 'Papelería de Prueba',
  ...cambios,
})
const copia = texto({ tabla: 'correccion', registroId: 'co-1', campo: 'version_anterior', lugar: 'Versión anterior de una corrección', antes: `asignadoA: ${DATO}`, despues: 'asignadoA: [dato personal borrado]' })
const problema = (status: number, errores: Record<string, string[]> = {}, detail = 'Detalle.') => json({ title: 'Los datos no son válidos.', detail, status, errors: errores }, status)
const lista = <T,>(elementos: T[]) => ({ elementos, pagina: 1, tamano: 100, total: elementos.length })

function api(extra: Record<string, Manejador> = {}, de: Partial<SolicitudConConstancia> = {}) {
  return conSesion({
    'GET /api/auth/me': () => json(usuarioAdmin),
    [`GET ${RUTA}`]: () => json({ solicitud, constancia: [], ...de }),
    [`POST ${RUTA}/buscar`]: () => json({ coincidencias: [texto(), copia], hayMas: false, cuentas: [] }),
    ...extra,
  })
}

const cuerpo = (de: ReturnType<typeof api>, clave: string) => de.peticiones.findLast((p) => `${p.metodo} ${p.ruta}` === clave)?.cuerpo

async function buscar(usuario: ReturnType<typeof renderizarApp>['usuario'], dato = DATO) {
  await usuario.type(await screen.findByLabelText('Dato que se va a borrar'), dato)
  await usuario.click(screen.getByRole('button', { name: 'Buscar' }))
}

describe('solicitudes de borrado', () => {
  it('para el cliente no existen y no se pide nada a la API', async () => {
    const falsa = conSesion({ 'GET /api/auth/me': () => json(usuarioCliente) })
    renderizarApp('/administracion/borrados/so-1')
    expect(await screen.findByText('Esta página no existe')).toBeTruthy()
    expect(falsa.peticiones.some((p) => p.ruta.startsWith('/api/supresiones'))).toBe(false)
  })

  it('la lista dice hasta cuándo hay plazo y cuáles se vencieron', async () => {
    api({
      'GET /api/supresiones': () =>
        json(lista([solicitud, { ...solicitud, id: 'so-2', limite: '2026-01-18' }, { ...solicitud, id: 'so-3', atendidaEn: '2026-12-30T15:00:00+00:00', borrados: 2 }, { ...solicitud, id: 'so-4', atendidaEn: '2026-12-29T15:00:00+00:00' }])),
    })
    renderizarApp('/administracion/borrados')
    expect(await screen.findByText('Abierta. Atiéndela a más tardar el 18 de enero de 2099.')).toBeTruthy()
    expect(screen.getByText('Vencida: el límite era el 18 de enero de 2026.')).toBeTruthy()
    expect(screen.getByText('Cerrada el 30 de diciembre de 2026.')).toBeTruthy()
    expect(screen.getByText('2 datos borrados.')).toBeTruthy()
    // Una cerrada ya no dice «todavía».
    const cerrada = screen.getByText('Cerrada el 29 de diciembre de 2026.').closest('a')!
    expect(cerrada.textContent).toContain('Se cerró sin borrar nada.')
    expect(cerrada.textContent).not.toContain('Todavía')
  })

  it('se registra desde la cuenta de la persona, y cómo llegó se elige de una lista, sin escribir nada', async () => {
    const falsa = api({
      'GET /api/usuarios': () => json(lista([cuenta, { ...cuenta, id: 'us-2', nombre: 'Persona eliminada', datosBorradosEn: '2026-12-30T15:00:00+00:00' }])),
      'POST /api/supresiones': () => json({ solicitud, constancia: [] }, 201),
    })
    const { usuario, direccion } = renderizarApp('/administracion/borrados/nueva?cuenta=us-1')
    const elegida = await screen.findByLabelText<HTMLSelectElement>(/Su cuenta en Vitae Tech/)
    expect(elegida.value).toBe('us-1')
    expect(within(elegida).queryByText(/Persona eliminada/)).toBeNull()
    await usuario.click(screen.getByRole('button', { name: 'Registrar solicitud' }))
    expect(screen.getByText('Elige cómo llegó la solicitud.')).toBeTruthy()
    // Lo que se escribe aquí no se borra después: solo se escribe el día, y lo que no es una fecha no se envía ni se guarda.
    const [dia, ...otros] = screen.getAllByRole<HTMLInputElement>('textbox')
    expect([dia!.id, otros]).toEqual(['solicitadaEn', []])
    const deHoy = dia!.value
    await usuario.clear(dia!)
    await usuario.type(dia!, 'Nombre Ficticio')
    const medio = screen.getByLabelText<HTMLSelectElement>('Cómo llegó')
    expect([...medio.options].map((o) => o.text)).toEqual(['Elige una opción', 'Por correo', 'Por teléfono', 'En persona', 'Por otro medio'])
    await usuario.selectOptions(medio, 'En persona')
    await usuario.click(screen.getByRole('button', { name: 'Registrar solicitud' }))
    expect(screen.getByText(/^Escribe la fecha como día\/mes\/año/)).toBeTruthy()
    expect(falsa.contar('POST /api/supresiones')).toBe(0)
    expect(JSON.stringify({ ...sessionStorage, ...localStorage })).not.toContain('Ficticio')
    await usuario.clear(dia!)
    await usuario.type(dia!, deHoy)
    expect(JSON.stringify({ ...sessionStorage, ...localStorage })).not.toContain('us-1')
    await usuario.click(screen.getByRole('button', { name: 'Registrar solicitud' }))
    await waitFor(() => expect(direccion()).toBe('/administracion/borrados/so-1'))
    expect(cuerpo(falsa, 'POST /api/supresiones')).toMatchObject({ medio: 'en_persona', usuarioId: 'us-1' })
  })
})

describe('tachar un dato', () => {
  it('muestra cómo queda cada texto y solo tacha los elegidos, después de confirmar', async () => {
    let borrado = false
    const falsa = api({
      [`GET ${RUTA}`]: () =>
        json({
          solicitud: { ...solicitud, borrados: borrado ? 1 : 0 },
          constancia: borrado ? [{ fecha: '2026-12-30T15:00:00+00:00', autorNombre: 'Técnico de Prueba', lugar: 'Diagnóstico', registroId: 'et-1' }] : [],
        }),
      [`POST ${RUTA}/buscar`]: () => json({ coincidencias: borrado ? [copia] : [texto(), copia], hayMas: false, cuentas: [] }),
      [`POST ${RUTA}/tachar`]: () => {
        borrado = true
        return sinContenido()
      },
    })
    const { usuario, direccion } = renderizarApp('/administracion/borrados/so-1')
    await buscar(usuario)
    expect(await screen.findByText('Está en 2 textos.')).toBeTruthy()
    // Nada viene elegido.
    const casilla = screen.getByRole<HTMLInputElement>('checkbox', { name: 'Diagnóstico' })
    expect(casilla.checked).toBe(false)
    expect(screen.queryByRole('button', { name: /^Borrar el dato/ })).toBeNull()
    expect(casilla.closest('li')!.textContent).toContain('VT-PRUEBA01, Marca Modelo. Servicio del 1 de diciembre de 2026. Papelería de Prueba')
    expect(casilla.closest('li')!.textContent).toMatch(/Queda: Lo trajo .*dato personal borrado/)
    expect(screen.getByRole('checkbox', { name: 'Versión anterior de una corrección' }).closest('li')!.textContent).toContain('Asignado a: ')

    await usuario.click(casilla)
    expect(screen.getByText('Queda 1 texto sin marcar: ahí el dato no se borra.')).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Borrar el dato en 1 texto' }))
    expect(screen.getByText('Marca la casilla para confirmar.')).toBeTruthy()
    expect(falsa.contar(`POST ${RUTA}/tachar`)).toBe(0)
    await usuario.click(screen.getByRole('checkbox', { name: /entiendo que no se puede deshacer/ }))
    await usuario.click(screen.getByRole('button', { name: 'Borrar el dato en 1 texto' }))

    expect(await screen.findByText('Borraste el dato en 1 texto.')).toBeTruthy()
    expect(cuerpo(falsa, `POST ${RUTA}/tachar`)).toEqual({
      fragmento: DATO,
      confirmo: true,
      registros: [{ tabla: 'etapa_servicio', registroId: 'et-1', campo: 'diagnostico' }],
    })
    expect(await screen.findByText('Está en 1 texto.')).toBeTruthy()
    expect(within(screen.getByRole('region', { name: 'Constancia' })).getByText('Diagnóstico')).toBeTruthy()
    // El dato no pasa por la dirección, ni de la página ni de la API, y no queda en el navegador.
    expect(direccion()).toBe('/administracion/borrados/so-1')
    expect(falsa.peticiones.some((p) => decodeURIComponent(`${p.ruta}?${p.parametros}`).includes('Zoila'))).toBe(false)
    expect(JSON.stringify({ ...sessionStorage, ...localStorage })).not.toContain('Zoila')
  })

  it('si un texto cambió desde la búsqueda, dice que no se borró nada', async () => {
    api({ [`POST ${RUTA}/tachar`]: () => problema(409, {}, 'No se borró nada: busca otra vez.') })
    const { usuario } = renderizarApp('/administracion/borrados/so-1')
    await buscar(usuario)
    await usuario.click(await screen.findByRole('button', { name: 'Marcar todos' }))
    await usuario.click(screen.getByRole('checkbox', { name: /entiendo que no se puede deshacer/ }))
    await usuario.click(screen.getByRole('button', { name: 'Borrar el dato en 2 textos' }))
    expect(await screen.findByText('No se borró nada: busca otra vez.')).toBeTruthy()
  })
})

it('borra la cuenta que apareció en la búsqueda, con su propia confirmación', async () => {
  const falsa = api({
    [`POST ${RUTA}/buscar`]: () => json({ coincidencias: [], hayMas: false, cuentas: [{ id: 'us-1', nombre: DATO, correo: 'zoila@ejemplo.test' }] }),
    [`POST ${RUTA}/cuenta`]: () => sinContenido(),
  })
  const { usuario } = renderizarApp('/administracion/borrados/so-1')
  await buscar(usuario)
  expect(await screen.findByText(/^Ese dato no está en ningún texto/)).toBeTruthy()
  await usuario.click(screen.getByRole('button', { name: 'Es la cuenta de esta persona' }))
  await usuario.click(screen.getByRole('button', { name: 'Borrar la cuenta' }))
  expect(falsa.contar(`POST ${RUTA}/cuenta`)).toBe(0)
  await usuario.click(screen.getByRole('checkbox', { name: /borrar esta cuenta no se puede deshacer/ }))
  await usuario.click(screen.getByRole('button', { name: 'Borrar la cuenta' }))
  expect(await screen.findByText('Borraste los datos de la cuenta.')).toBeTruthy()
  expect(cuerpo(falsa, `POST ${RUTA}/cuenta`)).toEqual({ usuarioId: 'us-1', confirmo: true })
})

it('muestra todos los archivos de un equipo y borra uno completo', async () => {
  const archivo: ArchivoDeEquipo = {
    id: 'ar-1', tipoContenido: 'image/jpeg', tamano: 2048, creadoEn: '2026-12-01T19:00:00+00:00', empresa: 'Papelería de Prueba',
    numeroOrden: null, descripcion: null, esFotoActual: false, borrado: false,
  }
  let borrado = false
  const falsa = api({
    [`GET ${RUTA}/archivos`]: (p) => (p.parametros.get('equipo') === 'VT-PRUEBA01' ? json([{ ...archivo, borrado }]) : problema(404)),
    [`POST ${RUTA}/archivos/ar-1/borrar`]: () => {
      borrado = true
      return sinContenido()
    },
  })
  vi.stubGlobal('scrollTo', vi.fn())
  const { usuario } = renderizarApp('/administracion/borrados/so-1')
  const codigo = await screen.findByLabelText('Código del equipo')
  await usuario.type(codigo, 'vt-otro')
  await usuario.click(screen.getByRole('button', { name: 'Ver sus archivos' }))
  expect(await screen.findByText('No existe un equipo con ese código.')).toBeTruthy()
  await usuario.clear(codigo)
  await usuario.type(codigo, 'vt-prueba01')
  await usuario.click(screen.getByRole('button', { name: 'Ver sus archivos' }))
  expect(await screen.findByText('Foto anterior del equipo')).toBeTruthy()
  await usuario.click(screen.getByRole('button', { name: 'Borrar este archivo' }))
  await usuario.click(screen.getByRole('button', { name: 'Borrar el archivo' }))
  expect(falsa.contar(`POST ${RUTA}/archivos/ar-1/borrar`)).toBe(0)
  await usuario.click(screen.getByRole('checkbox', { name: /^Se borra completo/ }))
  await usuario.click(screen.getByRole('button', { name: 'Borrar el archivo' }))
  expect(await screen.findByText('Ya se borró: en su lugar hay una imagen que lo dice.')).toBeTruthy()
})

describe('con la cuenta de la persona', () => {
  const conCuenta = (alBuscar: Manejador = () => json({ coincidencias: [], hayMas: false, cuentas: [] })) =>
    api(
      { 'GET /api/usuarios/us-1': () => json({ ...cuenta, nombre: 'Pepito Inventado' }), [`POST ${RUTA}/buscar`]: alBuscar },
      { solicitud: { ...solicitud, usuarioId: 'us-1', usuarioNombre: 'Pepito Inventado' } },
    )

  it('sugiere buscar su nombre completo y su correo, y con un toque los busca', async () => {
    const falsa = conCuenta()
    const { usuario } = renderizarApp('/administracion/borrados/so-1')
    await usuario.click(await screen.findByRole('button', { name: 'Buscar «Pepito Inventado»' }))
    await waitFor(() => expect(cuerpo(falsa, `POST ${RUTA}/buscar`)).toMatchObject({ fragmento: 'Pepito Inventado' }))
    expect(screen.getByLabelText<HTMLInputElement>('Dato que se va a borrar').value).toBe('Pepito Inventado')
    await screen.findByText(/^Ese dato no está en ningún texto/)
    await usuario.click(screen.getByRole('button', { name: 'Buscar «zoila@ejemplo.test»' }))
    await waitFor(() => expect(cuerpo(falsa, `POST ${RUTA}/buscar`)).toMatchObject({ fragmento: 'zoila@ejemplo.test' }))
  })

  it('si se busca solo una parte del nombre, avisa que el resto se queda y ofrece el completo', async () => {
    const falsa = conCuenta(() => json({ coincidencias: [texto({ antes: 'Lo trajo Pepito Inventado.', despues: 'Lo trajo [dato personal borrado] Inventado.' })], hayMas: false, cuentas: [] }))
    const { usuario } = renderizarApp('/administracion/borrados/so-1')
    await screen.findByRole('button', { name: 'Buscar «Pepito Inventado»' })
    await buscar(usuario, 'pepito')
    expect(await screen.findByText(/^«pepito» es solo una parte de «Pepito Inventado»/)).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Buscar el nombre completo' }))
    await waitFor(() => expect(cuerpo(falsa, `POST ${RUTA}/buscar`)).toMatchObject({ fragmento: 'Pepito Inventado' }))
    await waitFor(() => expect(screen.queryByText(/es solo una parte de/)).toBeNull())
  })

  it('antes de borrar la cuenta recomienda buscar, y deja de decirlo cuando ya se buscó', async () => {
    let quedan = [texto()]
    conCuenta(({ cuerpo: enviado }) => json({ coincidencias: (enviado as { fragmento: string }).fragmento.includes('@') ? [] : quedan, hayMas: false, cuentas: [] }))
    const { usuario } = renderizarApp('/administracion/borrados/so-1')
    expect(await screen.findByText('Falta buscar: «Pepito Inventado» y «zoila@ejemplo.test».')).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Ir a la búsqueda' }))
    expect(document.activeElement).toBe(screen.getByLabelText('Dato que se va a borrar'))
    // Da igual cómo se escriba, como en la búsqueda.
    await buscar(usuario, 'PEPITO  inventado')
    expect(await screen.findByText('«Pepito Inventado» sigue en 1 texto.')).toBeTruthy()
    expect(screen.getByText('Falta buscar: «zoila@ejemplo.test».')).toBeTruthy()
    quedan = []
    await usuario.click(screen.getByRole('button', { name: 'Buscar «Pepito Inventado»' }))
    await waitFor(() => expect(screen.queryByText(/sigue en 1 texto/)).toBeNull())
    await usuario.click(screen.getByRole('button', { name: 'Buscar «zoila@ejemplo.test»' }))
    await waitFor(() => expect(screen.queryByText('Antes de borrar la cuenta, busca en los textos')).toBeNull())
    // Es un consejo: el botón estuvo siempre.
    expect(screen.getByRole('button', { name: 'Borrar la cuenta' })).toBeTruthy()
  })
})

describe('cerrar la solicitud', () => {
  const cerrarla = (usuario: ReturnType<typeof renderizarApp>['usuario']) => usuario.click(screen.getByRole('button', { name: 'Cerrar la solicitud' }))

  it('sin haber borrado nada, avisa y pide confirmarlo', async () => {
    let cerrada = false
    const falsa = api({
      [`GET ${RUTA}`]: () => json({ solicitud: { ...solicitud, atendidaEn: cerrada ? '2026-12-30T15:00:00+00:00' : null }, constancia: [] }),
      [`POST ${RUTA}/cierre`]: () => {
        cerrada = true
        return sinContenido()
      },
    })
    const { usuario } = renderizarApp('/administracion/borrados/so-1')
    await screen.findByLabelText('Dato que se va a borrar')
    expect(screen.queryByText('Con esta solicitud no has borrado nada.')).toBeNull()
    await cerrarla(usuario)
    expect(await screen.findByText('Con esta solicitud no has borrado nada.')).toBeTruthy()
    const casilla = screen.getByRole('checkbox', { name: 'Revisé y quiero cerrarla sin borrar nada.' })
    await waitFor(() => expect(document.activeElement).toBe(casilla))
    await cerrarla(usuario)
    expect(screen.getByText('Marca la casilla para cerrarla así.')).toBeTruthy()
    expect(falsa.contar(`POST ${RUTA}/cierre`)).toBe(0)
    await usuario.click(casilla)
    await cerrarla(usuario)
    expect(await screen.findByText('Se cerró sin borrar nada.')).toBeTruthy()
    expect(falsa.peticiones.find((p) => p.ruta === `${RUTA}/cierre`)?.parametros.get('sinBorrar')).toBe('true')
  })

  it('si quedaron textos sin marcar, dice cuáles y pide confirmarlo', async () => {
    const falsa = api(
      { [`POST ${RUTA}/cierre`]: sinContenido },
      { solicitud: { ...solicitud, borrados: 1 }, constancia: [{ fecha: '2026-12-30T15:00:00+00:00', autorNombre: 'Técnico', lugar: 'Motivo', registroId: 'x' }] },
    )
    const { usuario } = renderizarApp('/administracion/borrados/so-1')
    await buscar(usuario)
    await screen.findByText('Está en 2 textos.')
    await cerrarla(usuario)
    expect(await screen.findByText(`«${DATO}» sigue en 2 textos que no marcaste.`)).toBeTruthy()
    expect(falsa.contar(`POST ${RUTA}/cierre`)).toBe(0)
    await usuario.click(screen.getByRole('checkbox', { name: 'Revisé esos textos y no hablan de esta persona.' }))
    await cerrarla(usuario)
    await waitFor(() => expect(falsa.contar(`POST ${RUTA}/cierre`)).toBe(1))
    expect(falsa.peticiones.find((p) => p.ruta === `${RUTA}/cierre`)?.parametros.has('sinBorrar')).toBe(false)
  })

  it('con todo borrado, se cierra de una vez', async () => {
    const falsa = api({ [`POST ${RUTA}/cierre`]: sinContenido }, { solicitud: { ...solicitud, borrados: 1 } })
    const { usuario } = renderizarApp('/administracion/borrados/so-1')
    await screen.findByLabelText('Dato que se va a borrar')
    await cerrarla(usuario)
    await waitFor(() => expect(falsa.contar(`POST ${RUTA}/cierre`)).toBe(1))
  })
})

it('una solicitud cerrada solo muestra su constancia', async () => {
  api({}, { solicitud: { ...solicitud, atendidaEn: '2026-12-30T15:00:00+00:00' } })
  renderizarApp('/administracion/borrados/so-1')
  expect(await screen.findByText('Cerrada el 30 de diciembre de 2026.')).toBeTruthy()
  expect(screen.getAllByRole('region').map((r) => r.getAttribute('aria-label'))).toEqual(['Solicitud', 'Constancia'])
  expect(screen.queryByRole('textbox')).toBeNull()
  expect(screen.queryByRole('combobox')).toBeNull()
  expect(screen.getByText('Se cerró sin borrar nada.')).toBeTruthy()
  expect(screen.queryByText(/Todavía no se ha borrado/)).toBeNull()
})

it('una cuenta borrada no ofrece editarla, invitarla ni reactivarla', async () => {
  api({
    'GET /api/usuarios/us-1': () => json({ ...cuenta, nombre: 'Persona eliminada', activo: false, datosBorradosEn: '2026-12-30T15:00:00+00:00' }),
    'GET /api/empresas': () => json(lista([])),
  })
  renderizarApp('/administracion/usuarios/us-1')
  expect(await screen.findByText(/^Sus datos se borraron el 30 de diciembre de 2026/)).toBeTruthy()
  expect(screen.getByText('Nunca llegó a autorizar el uso de sus datos en la aplicación.')).toBeTruthy()
  expect(screen.queryByRole('textbox')).toBeNull()
  expect(within(screen.getByRole('main')).queryAllByRole('button')).toEqual([])
})
