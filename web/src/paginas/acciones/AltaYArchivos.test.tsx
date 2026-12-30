import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Usuario } from '../../api/tipos.ts'
import { PAUSA_ENTRE_PASOS_MS } from '../../componentes/FormularioPorPasos.tsx'
import { conSesion, json, usuarioAdmin, usuarioCliente } from '../../pruebas/apiSimulada.ts'
import { apiDelEquipo, errorDeValidacion, FICHA } from '../../pruebas/accionesDePrueba.ts'
import { equipoDePrueba, ID_EQUIPO, pagina } from '../../pruebas/equiposDePrueba.ts'
import { mirarElPaso, renderizarApp } from '../../pruebas/renderizar.tsx'
import { TAMANO_MAXIMO } from './SubirArchivos.tsx'

type Api = ReturnType<typeof conSesion>
const enviado = (api: Api, ruta: string) => api.peticiones.find((p) => p.metodo === 'POST' && p.ruta === ruta)

const empresaFicticia = { id: '0b8a1f7e-0000-4000-8000-0000000000e2', nombre: 'Taller Ficticio', tipo: 'empresa', contacto: null, activa: true }
const empresaInactiva = { ...empresaFicticia, id: '0b8a1f7e-0000-4000-8000-0000000000e3', nombre: 'Empresa Cerrada', activa: false }

function apiDelAlta(usuario: Usuario, respuesta: () => Response = () => json({ ...equipoDePrueba, codigoQr: 'VT-PRUE0009' }, 201), extra: Parameters<typeof conSesion>[0] = {}) {
  return conSesion({
    'GET /api/auth/me': () => json(usuario),
    'GET /api/empresas': () => json(pagina([empresaFicticia, empresaInactiva])),
    'POST /api/equipos': respuesta,
    'GET /api/equipos/codigo/VT-PRUE0009': () => json({ ...equipoDePrueba, codigoQr: 'VT-PRUE0009', estado: 'pendiente' }),
    [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina([])),
    [`GET /api/equipos/${ID_EQUIPO}/interno`]: () => json(pagina([])),
    [`GET /api/equipos/${ID_EQUIPO}/foto`]: () => new Response('jpeg', { headers: { 'Content-Type': 'image/jpeg' } }),
    ...extra,
  })
}

type Persona = ReturnType<typeof renderizarApp>['usuario']

async function llenarIdentificacion(usuario: Persona, serial: string | RegExp = 'Serial') {
  await usuario.click(await screen.findByLabelText('Portátil'))
  await usuario.type(screen.getByLabelText('Marca'), 'Marca Ficticia')
  await usuario.type(screen.getByLabelText('Modelo'), 'Modelo Z')
  await usuario.type(screen.getByLabelText(serial), 'SN-FICT-0009')
}

async function llenarFicha(usuario: Persona, ram = '16') {
  await usuario.type(screen.getByLabelText('Procesador'), 'Procesador de prueba')
  await usuario.type(screen.getByLabelText('Memoria RAM en GB'), ram)
  await usuario.selectOptions(screen.getByLabelText('Tipo de almacenamiento'), 'ssd')
  await usuario.type(screen.getByLabelText('Almacenamiento en GB'), '512')
  await usuario.type(screen.getByLabelText('Sistema operativo'), 'Sistema de prueba')
  await usuario.type(screen.getByLabelText('Versión del sistema'), '24H2')
  await usuario.type(screen.getByLabelText('Uso principal'), 'Contabilidad')
  await usuario.type(screen.getByLabelText('Asignado a'), 'Recepción')
}

// Estas pruebas llenan la ficha técnica completa letra por letra: en la CI pasan de los 5 s por defecto.
describe('registrar equipo', () => {
  it('al llegar al máximo de registros por hora, dice cuánto falta y conserva lo escrito', async () => {
    const detail = 'Registraste 20 equipos en una hora, que es el máximo. Espera 12 minutos y vuelve a intentarlo.'
    apiDelAlta(usuarioCliente, () => json({ title: 'Demasiados registros', detail }, 429, { 'Retry-After': '720' }))
    const { usuario } = renderizarApp('/equipos/nuevo')
    await llenarIdentificacion(usuario, /Serial/)
    await usuario.type(screen.getByLabelText('Qué le pasa al equipo'), 'No enciende.')
    await usuario.click(screen.getByRole('button', { name: 'Registrar equipo' }))
    expect(await screen.findByText(detail)).toBeTruthy()
    expect((screen.getByLabelText('Qué le pasa al equipo') as HTMLTextAreaElement).value).toBe('No enciende.')
  })

  it('el cliente llena una página con lo que sabe y queda pendiente (RF-07)', async () => {
    const api = apiDelAlta(usuarioCliente)
    const { usuario, direccion } = renderizarApp('/equipos/nuevo')

    // Con una sola empresa no hay que elegirla.
    expect(await screen.findByText('Papelería de Prueba')).toBeTruthy()
    expect(screen.queryByLabelText('Empresa')).toBeNull()
    // Nada técnico: solo el tipo, la marca, el modelo, el serial y qué le pasa.
    expect(screen.getAllByRole('textbox').map((campo) => campo.id)).toEqual(['marca', 'modelo', 'serial', 'queLePasa'])

    await usuario.click(screen.getByRole('button', { name: 'Registrar equipo' }))
    await waitFor(() => expect(document.activeElement?.id).toBe('tipo'))
    expect(screen.getByText('Cuenta qué le pasa al equipo.')).toBeTruthy()
    expect(api.contar('POST /api/equipos')).toBe(0)

    // Sin el serial también se puede.
    await usuario.click(screen.getByLabelText('Portátil'))
    await usuario.type(screen.getByLabelText('Marca'), 'Marca Ficticia')
    await usuario.type(screen.getByLabelText('Modelo'), 'Modelo Z')
    await usuario.type(screen.getByLabelText('Qué le pasa al equipo'), 'No prende desde ayer.')
    await usuario.click(screen.getByRole('button', { name: 'Registrar equipo' }))

    await waitFor(() => expect(direccion()).toBe('/equipos/VT-PRUE0009'))
    expect(await screen.findByText(/Queda pendiente hasta que el técnico complete sus datos y lo confirme/)).toBeTruthy()
    expect(enviado(api, '/api/equipos')?.cuerpo).toEqual({
      empresaId: usuarioCliente.empresas[0]!.id,
      tipo: 'portatil',
      marca: 'Marca Ficticia',
      modelo: 'Modelo Z',
      serial: null,
      queLePasa: 'No prende desde ayer.',
    })
    expect(api.contar('GET /api/empresas')).toBe(0)
  })

  it('un registro rechazado dice por qué y se registra de nuevo con los datos copiados', async () => {
    const rechazado = {
      ...equipoDePrueba, empresaId: usuarioCliente.empresas[0]!.id, estado: 'rechazado' as const, ficha: null, serial: null, ultimoServicio: null,
      queLePasa: 'No prende desde ayer.', motivoRechazo: 'El modelo no corresponde a ese equipo.',
    }
    const api = apiDelAlta(usuarioCliente, undefined, { [`GET /api/equipos/codigo/${rechazado.codigoQr}`]: () => json(rechazado) })
    const { usuario, direccion } = renderizarApp(`/equipos/${rechazado.codigoQr}`)
    const aviso = await screen.findByRole('region', { name: 'Registro rechazado' })
    expect(within(aviso).getByText('El modelo no corresponde a ese equipo.')).toBeTruthy()
    await usuario.click(within(aviso).getByRole('link', { name: 'Registrarlo de nuevo' }))

    const modelo = (await screen.findByLabelText('Modelo')) as HTMLInputElement
    expect(modelo.value).toBe(rechazado.modelo)
    await usuario.clear(modelo)
    await usuario.type(modelo, 'Modelo correcto')
    await usuario.click(screen.getByRole('button', { name: 'Registrar equipo' }))
    await waitFor(() => expect(direccion()).toBe('/equipos/VT-PRUE0009'))
    expect(enviado(api, '/api/equipos')?.cuerpo).toEqual({
      empresaId: rechazado.empresaId, tipo: 'portatil', marca: rechazado.marca, modelo: 'Modelo correcto', serial: null, queLePasa: 'No prende desde ayer.',
    })
  })

  it('un error de la API en la ficha vuelve al paso que tiene ese campo', async () => {
    apiDelAlta(usuarioAdmin, () => errorDeValidacion({ 'Ficha.RamGb': ['Debe estar entre 1 y 4096.'] }))
    const { usuario } = renderizarApp('/equipos/nuevo')
    // Un paso no avanza con errores, y el foco va al primero.
    await screen.findByRole('option', { name: 'Taller Ficticio' })
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: ficha técnica' }))
    await mirarElPaso()
    expect(screen.getByText('Paso 1 de 3')).toBeTruthy()
    await waitFor(() => expect(document.activeElement?.id).toBe('empresaId'))

    await usuario.selectOptions(screen.getByLabelText('Empresa'), empresaFicticia.id)
    await llenarIdentificacion(usuario)
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: ficha técnica' }))
    await mirarElPaso()
    await waitFor(() => expect(document.activeElement).toBe(screen.getByRole('heading', { name: 'Ficha técnica' })))
    await llenarFicha(usuario)
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: más datos' }))
    await mirarElPaso()
    await usuario.click(await screen.findByRole('button', { name: 'Registrar equipo' }))

    expect(await screen.findByText('Paso 2 de 3')).toBeTruthy()
    const ram = screen.getByLabelText('Memoria RAM en GB')
    await waitFor(() => expect(document.activeElement).toBe(ram))
    expect(ram.getAttribute('aria-invalid')).toBe('true')
    expect(screen.getByText('Debe estar entre 1 y 4096.')).toBeTruthy()
  })

  it('el técnico elige entre las empresas activas y puede abrir el primer servicio', async () => {
    const api = apiDelAlta(usuarioAdmin)
    const { usuario } = renderizarApp('/equipos/nuevo')
    const empresa = await screen.findByLabelText('Empresa')
    await waitFor(() => expect(within(empresa).getAllByRole('option').map((o) => o.textContent)).toEqual(['Elige la empresa', 'Taller Ficticio']))
    await usuario.selectOptions(empresa, empresaFicticia.id)
    await llenarIdentificacion(usuario)
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: ficha técnica' }))
    await mirarElPaso()
    await llenarFicha(usuario)
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: más datos' }))
    await mirarElPaso()
    await usuario.type(await screen.findByLabelText(/Lo que busca el cliente/), 'No carga la batería.')
    await usuario.click(screen.getByRole('button', { name: 'Registrar equipo' }))

    expect(await screen.findByText(/Su primer servicio quedó abierto en Ingreso/)).toBeTruthy()
    expect(enviado(api, '/api/equipos')?.cuerpo).toMatchObject({
      empresaId: empresaFicticia.id,
      serial: 'SN-FICT-0009',
      ficha: { procesador: 'Procesador de prueba', ramGb: 16, almacenamientoTipo: 'ssd', almacenamientoGb: 512, fechaCompra: null },
      loQueBuscaCliente: 'No carga la batería.',
    })
  })

  it('el borrador del alta es de cada persona y se borra al cerrar sesión', async () => {
    apiDelAlta(usuarioCliente)
    const primera = renderizarApp('/equipos/nuevo')
    await primera.usuario.type(await screen.findByLabelText('Marca'), 'Marca a medias')
    await waitFor(() => expect(Object.keys(sessionStorage)).toEqual([`vitae-borrador:${usuarioCliente.id}:alta-de-equipo`]))

    // Otra persona en la misma pestaña no lo ve.
    document.body.innerHTML = ''
    apiDelAlta({ ...usuarioCliente, id: '0b8a1f7e-0000-4000-8000-000000000099' })
    renderizarApp('/equipos/nuevo')
    expect(((await screen.findByLabelText('Marca')) as HTMLInputElement).value).toBe('')

    // Al cerrar sesión no queda ninguno.
    document.body.innerHTML = ''
    apiDelAlta(usuarioCliente)
    const { usuario, direccion } = renderizarApp('/equipos/nuevo')
    expect(((await screen.findByLabelText('Marca')) as HTMLInputElement).value).toBe('Marca a medias')
    const salir = conSesion({ 'GET /api/auth/me': () => json(usuarioCliente), 'POST /api/auth/logout': () => new Response(null, { status: 204 }) })
    await usuario.click(screen.getByRole('button', { name: 'Cerrar sesión' }))
    await waitFor(() => expect(direccion()).toMatch(/^\/entrar/))
    expect(salir.contar('POST /api/auth/logout')).toBe(1)
    expect(Object.keys(sessionStorage).filter((clave) => clave.startsWith('vitae-borrador:'))).toEqual([])
  })
})

describe('evidencias y foto', () => {
  const imagen = (nombre = 'temperatura.png', tamano = 1024, tipo = 'image/png') =>
    new File([new Uint8Array(tamano)], nombre, { type: tipo })

  it('sube una evidencia con su tipo, su descripción y el archivo en multipart', async () => {
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      extra: {
        'GET /api/servicios/e5': () => json({ id: 'e5', numeroOrden: 2 }),
        'POST /api/servicios/e5/evidencias': () => json({}, 201),
      },
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/servicios/e5/evidencia`)
    await usuario.click(await screen.findByLabelText('Captura'))
    await usuario.type(screen.getByLabelText(/^Descripción/), 'Temperatura después de la limpieza')
    await usuario.upload(screen.getByLabelText('Archivo'), imagen())
    expect(await screen.findByRole('img', { name: 'Vista previa del archivo elegido.' })).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Subir evidencia' }))

    await waitFor(() => expect(direccion()).toBe(FICHA))
    const peticion = enviado(api, '/api/servicios/e5/evidencias')
    expect(peticion?.cabeceras.get('Content-Type')).toBeNull()
    expect(peticion?.datos?.get('tipo')).toBe('captura')
    expect(peticion?.datos?.get('descripcion')).toBe('Temperatura después de la limpieza')
    expect((peticion!.datos!.get('archivo') as File).name).toBe('temperatura.png')
  })

  it('no sube un archivo de más de 10 MB ni uno que no corresponde al tipo', async () => {
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      extra: { 'GET /api/servicios/e5': () => json({ id: 'e5', numeroOrden: 2 }) },
    })
    const { usuario } = renderizarApp(`${FICHA}/servicios/e5/evidencia`)
    await usuario.click(await screen.findByLabelText('Resultado de herramienta'))
    const campo = screen.getByLabelText('Archivo')

    fireEvent.change(campo, { target: { files: [imagen()] } })
    await usuario.click(screen.getByRole('button', { name: 'Subir evidencia' }))
    expect(await screen.findByText('Ese archivo no es un PDF ni un texto.')).toBeTruthy()

    fireEvent.change(campo, { target: { files: [imagen('informe.pdf', TAMANO_MAXIMO + 1, 'application/pdf')] } })
    await usuario.click(screen.getByRole('button', { name: 'Subir evidencia' }))
    expect(await screen.findByText('El archivo pesa más de 10 MB (10,0 MB). Elige uno más liviano.')).toBeTruthy()
    expect(api.peticiones.filter((p) => p.ruta.endsWith('/evidencias'))).toEqual([])
  })

  it('cambiar la foto pide el porqué y lo envía con la foto', async () => {
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      extra: { [`POST /api/equipos/${ID_EQUIPO}/foto`]: () => json({}, 201) },
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/foto`)
    await usuario.upload(await screen.findByLabelText('Foto'), imagen('equipo.jpg', 2048, 'image/jpeg'))
    await usuario.type(screen.getByLabelText(/Por qué la cambias/), 'La anterior estaba borrosa.')
    await usuario.click(screen.getByRole('button', { name: 'Cambiar foto' }))

    await waitFor(() => expect(direccion()).toBe(FICHA))
    const datos = enviado(api, `/api/equipos/${ID_EQUIPO}/foto`)?.datos
    expect((datos!.get('archivo') as File).name).toBe('equipo.jpg')
    expect(datos?.get('motivo')).toBe('La anterior estaba borrosa.')
    expect(datos?.get('versionEquipo')).toBe(String(equipoDePrueba.version))
    expect(await screen.findByText('Cambiaste la foto del equipo.')).toBeTruthy()
  })
})

describe('parte interna', () => {
  const version = {
    id: 'pi1',
    eventoId: 'e5',
    tipoEvento: 'servicio',
    fechaEvento: '2026-12-18T18:38:00+00:00',
    numeroOrden: 2,
    version: 1,
    notas: 'Cliente frecuente',
    precio: 150_000,
    minutosInvertidos: 60,
    motivoCambio: null,
    fecha: '2026-12-18T19:00:00+00:00',
    autorId: usuarioAdmin.id,
    autorNombre: usuarioAdmin.nombre,
  }

  it('edita la versión vigente con su motivo y lee el precio con puntos', async () => {
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      extra: {
        'GET /api/eventos/e5/interno': () => json([version]),
        'POST /api/eventos/e5/interno': () => json({}, 201),
      },
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/eventos/e5/interno`)
    const precio = (await screen.findByLabelText(/Precio en pesos/)) as HTMLInputElement
    expect(precio.value).toBe('150.000')
    const versiones = screen.getByRole('region', { name: 'Versiones guardadas' })
    expect(within(versiones).getByText(/^Versión 1, del/).textContent).toMatch(/^Versión 1, del 18 de diciembre de 2026/)

    await usuario.clear(precio)
    await usuario.type(precio, '180.000')
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))
    expect(await screen.findByText('Escribe por qué cambia: la versión anterior se conserva.')).toBeTruthy()

    await usuario.type(screen.getByLabelText('Por qué cambia'), 'Se agregó el repuesto.')
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, '/api/eventos/e5/interno')?.cuerpo).toEqual({
      versionActual: 1,
      notas: 'Cliente frecuente',
      precio: 180_000,
      minutosInvertidos: 60,
      motivoCambio: 'Se agregó el repuesto.',
    })
  })

  it('si otra persona guardó antes, lo dice sin perder lo escrito', async () => {
    apiDelEquipo({
      usuario: usuarioAdmin,
      extra: {
        'GET /api/eventos/e5/interno': () => json([]),
        'POST /api/eventos/e5/interno': () =>
          json({ title: 'Versión desactualizada', detail: 'Alguien guardó otra versión. Recarga la página.', status: 409 }, 409),
      },
    })
    const { usuario } = renderizarApp(`${FICHA}/eventos/e5/interno`)
    await usuario.type(await screen.findByLabelText(/^Notas/), 'Pagó en efectivo.')
    await usuario.click(screen.getByRole('button', { name: 'Guardar parte interna' }))
    expect(await screen.findByText('Alguien guardó otra versión. Recarga la página.')).toBeTruthy()
    expect((screen.getByLabelText(/^Notas/) as HTMLTextAreaElement).value).toBe('Pagó en efectivo.')
  })
})

describe('toque doble al cambiar de paso', () => {
  // El reloj lo mueve la prueba: así el segundo toque llega siempre dentro de la pausa, aunque el computador esté lento.
  let ahora = 0
  beforeEach(() => {
    ahora = performance.now()
    vi.spyOn(performance, 'now').mockImplementation(() => ahora)
  })

  async function hastaElPaso2(repetir: (usuario: ReturnType<typeof renderizarApp>['usuario']) => Promise<void>) {
    const api = apiDelAlta(usuarioAdmin)
    const { usuario, direccion } = renderizarApp('/equipos/nuevo')
    await screen.findByRole('option', { name: 'Taller Ficticio' })
    await usuario.selectOptions(screen.getByLabelText('Empresa'), empresaFicticia.id)
    await usuario.click(screen.getByLabelText('Portátil'))
    await usuario.type(screen.getByLabelText('Marca'), 'Marca')
    await usuario.type(screen.getByLabelText('Modelo'), 'Modelo')
    await usuario.type(screen.getByLabelText('Serial'), 'SN-1')
    await usuario.click(screen.getByRole('button', { name: 'Siguiente: ficha técnica' }))
    await screen.findByText('Paso 2 de 3')
    await repetir(usuario)
    return { usuario, direccion, api }
  }

  // En el celular, el segundo toque caía en el botón que aparecía en el lugar de "Siguiente".
  it.each([
    ['button', 'Paso anterior'],
    ['button', 'Siguiente: más datos'],
    ['link', 'Cancelar'],
  ])('el segundo toque no hace nada aunque caiga en %s "%s"', async (rol, nombre) => {
    const { direccion } = await hastaElPaso2((usuario) => usuario.click(screen.getByRole(rol, { name: nombre })))
    expect(screen.getByText('Paso 2 de 3')).toBeTruthy()
    expect(direccion()).toBe('/equipos/nuevo')
    expect(document.querySelectorAll('[aria-invalid="true"]')).toHaveLength(0)
  })

  it('pasado un momento, los botones responden otra vez', async () => {
    const { usuario } = await hastaElPaso2(async (u) => {
      ahora += PAUSA_ENTRE_PASOS_MS - 1
      await u.click(screen.getByRole('button', { name: 'Paso anterior' }))
      expect(screen.getByText('Paso 2 de 3')).toBeTruthy()
      ahora += 1
    })
    await usuario.click(screen.getByRole('button', { name: 'Paso anterior' }))
    expect(await screen.findByText('Paso 1 de 3')).toBeTruthy()
  })
})

describe('por revisar', () => {
  it('el técnico llega a la cola desde el panel; el cliente no tiene panel en su menú', async () => {
    const api = conSesion({
      'GET /api/auth/me': () => json(usuarioAdmin),
      'GET /api/equipos': () => json(pagina([{ ...equipoDePrueba, estado: 'pendiente' }], 7, 1, 5)),
    })
    const { usuario, direccion } = renderizarApp('/panel')
    await usuario.click(await screen.findByRole('link', { name: 'Ver los 7: Por revisar' }))
    expect(direccion()).toBe('/revision')
    expect(await screen.findByRole('heading', { level: 1, name: 'Por revisar' })).toBeTruthy()
    await screen.findByRole('link', { name: /VT-PRUE0001/ })
    expect(api.peticiones.at(-1)?.parametros.get('estado')).toBe('pendiente')
    expect(screen.queryByRole('link', { name: 'Registrar equipo' })).toBeNull()

    document.body.innerHTML = ''
    conSesion()
    renderizarApp('/equipos')
    expect(await screen.findByRole('link', { name: 'Registrar equipo' })).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Panel' })).toBeNull()
  })
})
