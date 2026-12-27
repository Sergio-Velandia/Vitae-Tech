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
  motivo: 'Lo pidió por correo.',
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
        json(lista([solicitud, { ...solicitud, id: 'so-2', limite: '2026-01-18' }, { ...solicitud, id: 'so-3', atendidaEn: '2026-12-30T15:00:00+00:00', borrados: 2 }])),
    })
    renderizarApp('/administracion/borrados')
    expect(await screen.findByText('Abierta. Atiéndela a más tardar el 18 de enero de 2099.')).toBeTruthy()
    expect(screen.getByText('Vencida: el límite era el 18 de enero de 2026.')).toBeTruthy()
    expect(screen.getByText('Cerrada el 30 de diciembre de 2026.')).toBeTruthy()
    expect(screen.getByText('2 datos borrados.')).toBeTruthy()
  })

  it('se registra desde la cuenta de la persona, y el motivo que la nombra se corrige en su campo', async () => {
    let intentos = 0
    const falsa = api({
      'GET /api/usuarios': () => json(lista([cuenta, { ...cuenta, id: 'us-2', nombre: 'Persona eliminada', datosBorradosEn: '2026-12-30T15:00:00+00:00' }])),
      'POST /api/supresiones': () => (++intentos === 1 ? problema(400, { Motivo: ['El motivo repite el dato que se borra.'] }) : json({ solicitud, constancia: [] }, 201)),
    })
    const { usuario, direccion } = renderizarApp('/administracion/borrados/nueva?cuenta=us-1')
    const elegida = await screen.findByLabelText<HTMLSelectElement>(/Su cuenta en Vitae Tech/)
    expect(elegida.value).toBe('us-1')
    expect(within(elegida).queryByText(/Persona eliminada/)).toBeNull()
    await usuario.click(screen.getByRole('button', { name: 'Registrar solicitud' }))
    expect(screen.getByText('Escribe el motivo.')).toBeTruthy()
    await usuario.type(screen.getByLabelText('Motivo'), `Lo pidió ${DATO}`)
    await usuario.click(screen.getByRole('button', { name: 'Registrar solicitud' }))
    expect(await screen.findByText('El motivo repite el dato que se borra.')).toBeTruthy()
    // Lo escrito aquí puede nombrar a la persona: no queda en el navegador.
    expect(JSON.stringify({ ...sessionStorage, ...localStorage })).not.toContain(DATO)

    await usuario.clear(screen.getByLabelText('Motivo'))
    await usuario.type(screen.getByLabelText('Motivo'), 'Lo pidió por correo.')
    await usuario.click(screen.getByRole('button', { name: 'Registrar solicitud' }))
    await waitFor(() => expect(direccion()).toBe('/administracion/borrados/so-1'))
    expect(cuerpo(falsa, 'POST /api/supresiones')).toMatchObject({ motivo: 'Lo pidió por correo.', usuarioId: 'us-1' })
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

  it('si el motivo repite el dato, lleva a corregirlo', async () => {
    const falsa = api({
      [`POST ${RUTA}/buscar`]: () => problema(400, { Motivo: ['El motivo repite el dato que se borra.'] }),
      [`PUT ${RUTA}/motivo`]: () => sinContenido(),
    })
    const { usuario } = renderizarApp('/administracion/borrados/so-1')
    await buscar(usuario)
    expect(await screen.findByText('El motivo repite el dato que se borra.')).toBeTruthy()
    const motivo = screen.getByLabelText('Por qué se borran')
    await waitFor(() => expect(document.activeElement).toBe(motivo))
    await usuario.clear(motivo)
    await usuario.type(motivo, 'Lo pidió por teléfono.')
    await usuario.click(screen.getByRole('button', { name: 'Guardar motivo' }))
    expect(await screen.findByText('Cambiaste el motivo.')).toBeTruthy()
    expect(cuerpo(falsa, `PUT ${RUTA}/motivo`)).toEqual({ motivo: 'Lo pidió por teléfono.' })
    expect(screen.queryByText('El motivo repite el dato que se borra.')).toBeNull()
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

it('una solicitud cerrada solo muestra su constancia', async () => {
  api({}, { solicitud: { ...solicitud, atendidaEn: '2026-12-30T15:00:00+00:00' } })
  renderizarApp('/administracion/borrados/so-1')
  expect(await screen.findByText('Cerrada el 30 de diciembre de 2026.')).toBeTruthy()
  expect(screen.getAllByRole('region').map((r) => r.getAttribute('aria-label'))).toEqual(['Motivo', 'Constancia'])
  expect(screen.queryByRole('textbox')).toBeNull()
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
