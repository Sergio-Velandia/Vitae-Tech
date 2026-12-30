import { act, screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it, onTestFinished, vi } from 'vitest'
import type { Empresa, UsuarioAdministrado } from '../../api/tipos.ts'
import { conSesion, json, sinContenido, usuarioAdmin, usuarioCliente, type PeticionSimulada } from '../../pruebas/apiSimulada.ts'
import { renderizarApp } from '../../pruebas/renderizar.tsx'

type Manejador = (peticion: PeticionSimulada) => Response | Promise<Response>

const papeleria: Empresa = { id: 'em-1', nombre: 'Papelería de Prueba', tipo: 'empresa', contacto: 'contacto@ejemplo.test', activa: true, version: 3 }
const taller: Empresa = { id: 'em-2', nombre: 'Taller Ficticio', tipo: 'empresa', contacto: '300 000 0000', activa: true, version: 3 }
const cerrada: Empresa = { id: 'em-3', nombre: 'Persona Ficticia', tipo: 'persona_natural', contacto: 'persona@ejemplo.test', activa: false, version: 3 }
const empresas = [papeleria, taller, cerrada]

const cliente = (cambios: Partial<UsuarioAdministrado> = {}): UsuarioAdministrado => ({
  id: 'us-1',
  nombre: 'Cliente Ficticio',
  correo: 'cliente@ejemplo.test',
  rol: 'cliente',
  activo: true,
  datosBorradosEn: null,
  version: 5,
  empresaIds: [papeleria.id],
  tieneContrasena: false,
  autorizaciones: [],
  ...cambios,
})
const tecnico: UsuarioAdministrado = { ...cliente(), id: usuarioAdmin.id, nombre: usuarioAdmin.nombre, correo: usuarioAdmin.correo, rol: 'admin', empresaIds: [], tieneContrasena: true }

const lista = <T,>(elementos: T[]) => ({ elementos, pagina: 1, tamano: 100, total: elementos.length })

function apiAdmin(extra: Record<string, Manejador> = {}) {
  return conSesion({
    'GET /api/auth/me': () => json(usuarioAdmin),
    'GET /api/empresas': () => json(lista(empresas)),
    ...extra,
  })
}

type Api = ReturnType<typeof apiAdmin>
const cuerpoDe = (api: Api, metodo: string, ruta: string) => api.peticiones.find((p) => p.metodo === metodo && p.ruta === ruta)?.cuerpo
/** Lo que dice una tarjeta de la lista, línea por línea. */
const lineasDe = (tarjeta: HTMLElement) => [...tarjeta.children].map((linea) => linea.textContent).join(' | ')
const tarjetas = (prefijo: string) =>
  screen.getAllByRole('link').filter((a) => {
    const destino = a.getAttribute('href') ?? ''
    return destino.startsWith(prefijo) && !/\/(nueva|nuevo)$/.test(destino)
  })

describe('acceso', () => {
  it('el menú del técnico tiene Administración; el del cliente no', async () => {
    apiAdmin({ 'GET /api/equipos': () => json(lista([])) })
    renderizarApp('/equipos')
    const menu = await screen.findByRole('navigation', { name: 'Principal' })
    expect(within(menu).getAllByRole('link').map((a) => a.textContent)).toEqual(['Panel', 'Equipos', 'Administración'])

    document.body.innerHTML = ''
    conSesion()
    renderizarApp('/equipos')
    const menuCliente = await screen.findByRole('navigation', { name: 'Principal' })
    expect(within(menuCliente).getAllByRole('link').map((a) => a.textContent)).toEqual(['Equipos'])
  })

  it.each(['/administracion', '/administracion/empresas/em-1', '/administracion/usuarios/nuevo', '/administracion/usuarios/us-1'])(
    'para el cliente, %s no existe y no se pide nada a la API',
    async (ruta) => {
      const api = conSesion({ 'GET /api/auth/me': () => json(usuarioCliente) })
      renderizarApp(ruta)
      expect(await screen.findByText('Esta página no existe')).toBeTruthy()
      expect(api.peticiones.filter((p) => p.ruta.startsWith('/api/empresas') || p.ruta.startsWith('/api/usuarios'))).toEqual([])
    },
  )
})

describe('empresas', () => {
  it('/administracion lleva a la lista de empresas, con su tipo y su estado', async () => {
    apiAdmin()
    const { direccion } = renderizarApp('/administracion')
    expect(await screen.findByText('3 empresas.')).toBeTruthy()
    expect(direccion()).toBe('/administracion/empresas')
    expect(tarjetas('/administracion/empresas/').map(lineasDe)).toEqual([
      'Papelería de Prueba | Empresa. Activa. | contacto@ejemplo.test',
      'Taller Ficticio | Empresa. Activa. | 300 000 0000',
      'Persona Ficticia | Persona natural. Inactiva: sus clientes no ven sus equipos. | persona@ejemplo.test',
    ])
    expect(within(screen.getByRole('navigation', { name: 'Administración' })).getByRole('link', { name: 'Empresas' }).getAttribute('aria-current')).toBe('page')
  })

  it('crea una empresa: pide los datos que faltan y abre su página', async () => {
    const nueva: Empresa = { id: 'em-9', nombre: 'Ferretería Inventada', tipo: 'persona_natural', contacto: '311 111 1111', activa: true, version: 3 }
    const api = apiAdmin({
      'POST /api/empresas': () => json(nueva, 201),
      'GET /api/empresas/em-9': () => json(nueva),
    })
    const { usuario, direccion } = renderizarApp('/administracion/empresas/nueva')
    await usuario.click(await screen.findByRole('button', { name: 'Crear empresa' }))
    expect(screen.getByText('Escribe el nombre o la razón social.')).toBeTruthy()
    expect(screen.getByText('Elige si es una empresa o una persona natural.')).toBeTruthy()
    expect(screen.getByText('Escribe un correo o un teléfono de contacto.')).toBeTruthy()
    expect(api.contar('POST /api/empresas')).toBe(0)

    await usuario.type(screen.getByLabelText('Nombre o razón social'), '  Ferretería Inventada ')
    await usuario.click(screen.getByRole('radio', { name: 'Persona natural' }))
    await usuario.type(screen.getByLabelText('Contacto'), '311 111 1111')
    await usuario.click(screen.getByRole('button', { name: 'Crear empresa' }))

    await waitFor(() => expect(direccion()).toBe('/administracion/empresas/em-9'))
    expect(cuerpoDe(api, 'POST', '/api/empresas')).toEqual({ nombre: 'Ferretería Inventada', tipo: 'persona_natural', contacto: '311 111 1111' })
    expect(await screen.findByText('Creaste Ferretería Inventada.')).toBeTruthy()
  })

  it('edita una empresa sin cambiar si está activa', async () => {
    const api = apiAdmin({
      'GET /api/empresas/em-2': () => json(taller),
      'PUT /api/empresas/em-2': () => json({ ...taller, contacto: '322 222 2222' }),
    })
    const { usuario, direccion } = renderizarApp('/administracion/empresas/em-2')
    const contacto = await screen.findByLabelText('Contacto')
    await usuario.clear(contacto)
    await usuario.type(contacto, '322 222 2222')
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))

    await waitFor(() => expect(direccion()).toBe('/administracion/empresas'))
    expect(cuerpoDe(api, 'PUT', '/api/empresas/em-2')).toEqual({ nombre: 'Taller Ficticio', tipo: 'empresa', contacto: '322 222 2222', activa: true, version: 3 })
    expect(await screen.findByText('Guardaste los cambios de Taller Ficticio.')).toBeTruthy()
  })

  it('desactiva una empresa después de explicar qué pasa', async () => {
    let activa = true
    const api = apiAdmin({
      'GET /api/empresas/em-2': () => json({ ...taller, activa }),
      'DELETE /api/empresas/em-2': () => {
        activa = false
        return sinContenido()
      },
    })
    const { usuario, direccion } = renderizarApp('/administracion/empresas/em-2')
    await usuario.click(await screen.findByRole('link', { name: 'Desactivar empresa' }))
    expect(await screen.findByText('No se borra nada: sus equipos, su historial y sus clientes se conservan.')).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Desactivar empresa' }))

    await waitFor(() => expect(direccion()).toBe('/administracion/empresas/em-2'))
    expect(api.contar('DELETE /api/empresas/em-2')).toBe(1)
    expect(await screen.findByText('Desactivaste Taller Ficticio. Sus clientes ya no ven sus equipos.')).toBeTruthy()
    expect(screen.getByRole('button', { name: 'Reactivar empresa' })).toBeTruthy()
  })

  it('reactiva una empresa inactiva', async () => {
    let activa = false
    const api = apiAdmin({
      'GET /api/empresas/em-3': () => json({ ...cerrada, activa }),
      'PUT /api/empresas/em-3': () => {
        activa = true
        return json({ ...cerrada, activa })
      },
    })
    const { usuario } = renderizarApp('/administracion/empresas/em-3')
    await usuario.click(await screen.findByRole('button', { name: 'Reactivar empresa' }))
    expect(await screen.findByRole('link', { name: 'Desactivar empresa' })).toBeTruthy()
    expect(cuerpoDe(api, 'PUT', '/api/empresas/em-3')).toEqual({ nombre: 'Persona Ficticia', tipo: 'persona_natural', contacto: 'persona@ejemplo.test', activa: true, version: 3 })
  })
})

describe('usuarios', () => {
  it('la lista dice el rol, el estado de la cuenta y las empresas de cada cliente', async () => {
    apiAdmin({
      'GET /api/usuarios': () =>
        json(lista([tecnico, cliente(), cliente({ id: 'us-2', nombre: 'Otra Clienta', tieneContrasena: true, empresaIds: [papeleria.id, taller.id] }), cliente({ id: 'us-3', nombre: 'Sin Acceso', activo: false, empresaIds: [] })])),
    })
    renderizarApp('/administracion/usuarios')
    expect(await screen.findByText('4 usuarios.')).toBeTruthy()
    expect(tarjetas('/administracion/usuarios/').map(lineasDe)).toEqual([
      'Técnico de Prueba | tecnico@ejemplo.test | Técnico. Activa.',
      'Cliente Ficticio | cliente@ejemplo.test | Cliente. Sin contraseña: falta el enlace de invitación. | Papelería de Prueba',
      'Otra Clienta | cliente@ejemplo.test | Cliente. Activa. | Papelería de Prueba, Taller Ficticio',
      'Sin Acceso | cliente@ejemplo.test | Cliente. Inactiva: no puede iniciar sesión. | Sin empresa asignada.',
    ])
  })

  it('crea un cliente sin contraseña, le asigna sus empresas y avisa la que no se asignó', async () => {
    const creado = cliente({ id: 'us-9', nombre: 'Cliente Nuevo', correo: 'nuevo@ejemplo.test', empresaIds: [] })
    const api = apiAdmin({
      'POST /api/usuarios': () => json(creado, 201),
      'PUT /api/usuarios/us-9/membresias/em-1': sinContenido,
      'PUT /api/usuarios/us-9/membresias/em-2': () => json({ title: 'Falla', status: 500 }, 500),
      'GET /api/usuarios/us-9': () => json({ ...creado, empresaIds: [papeleria.id] }),
    })
    const { usuario, direccion } = renderizarApp('/administracion/usuarios/nuevo')
    // Solo se ofrecen las empresas activas.
    const casillas = await screen.findByRole('group', { name: 'Empresas (opcional)' })
    const autorizo = screen.getByRole<HTMLInputElement>('checkbox', { name: /^Esta persona me autorizó/ })
    expect(autorizo.checked).toBe(false)
    expect(within(casillas).getAllByRole('checkbox').map((c) => c.closest('label')?.textContent)).toEqual(['Papelería de Prueba', 'Taller Ficticio'])
    expect(screen.queryByLabelText(/Contraseña/)).toBeNull()

    await usuario.type(screen.getByLabelText('Nombre completo'), 'Cliente Nuevo')
    await usuario.type(screen.getByLabelText('Correo'), 'nuevo@ejemplo')
    await usuario.click(screen.getByRole('button', { name: 'Crear cliente' }))
    expect(screen.getByText('Escribe un correo completo, como nombre@empresa.com.')).toBeTruthy()
    await usuario.type(screen.getByLabelText('Correo'), '.test')
    await usuario.click(screen.getByRole('checkbox', { name: 'Papelería de Prueba' }))
    await usuario.click(screen.getByRole('checkbox', { name: 'Taller Ficticio' }))
    await usuario.click(screen.getByRole('button', { name: 'Crear cliente' }))
    // Sin declarar que la persona autorizó, no se crea.
    expect(screen.getByText(/^Marca la casilla si la persona te autorizó/)).toBeTruthy()
    expect(api.contar('POST /api/usuarios')).toBe(0)
    await usuario.click(autorizo)
    await usuario.click(screen.getByRole('button', { name: 'Crear cliente' }))

    await waitFor(() => expect(direccion()).toBe('/administracion/usuarios/us-9'))
    expect(cuerpoDe(api, 'POST', '/api/usuarios')).toEqual({ nombre: 'Cliente Nuevo', correo: 'nuevo@ejemplo.test', rol: 'cliente', personaAutorizo: true })
    expect(await screen.findByText('Creaste la cuenta de Cliente Nuevo, pero no se asignó Taller Ficticio. Asígnala aquí abajo.')).toBeTruthy()
  })

  it('un correo repetido se explica junto al campo', async () => {
    apiAdmin({
      'POST /api/usuarios': () => json({ title: 'Correo en uso', detail: 'Ya existe un usuario con ese correo.', status: 409 }, 409),
    })
    const { usuario } = renderizarApp('/administracion/usuarios/nuevo')
    await usuario.type(await screen.findByLabelText('Nombre completo'), 'Cliente Repetido')
    await usuario.type(screen.getByLabelText('Correo'), 'cliente@ejemplo.test')
    await usuario.click(screen.getByRole('checkbox', { name: /^Esta persona me autorizó/ }))
    await usuario.click(screen.getByRole('button', { name: 'Crear cliente' }))
    expect(await screen.findByText('Ya existe un usuario con ese correo.')).toBeTruthy()
  })

  it('muestra cuándo y cómo autorizó un cliente, y nada de eso para el técnico', async () => {
    apiAdmin({
      'GET /api/usuarios/us-1': () =>
        json(cliente({ autorizaciones: [
          { versionAviso: 2, fecha: '2026-12-26T15:00:00+00:00', medio: 'al_entrar' },
          { versionAviso: 1, fecha: '2026-12-20T15:00:00+00:00', medio: 'declarada_por_tecnico' },
        ] })),
      [`GET /api/usuarios/${tecnico.id}`]: () => json(tecnico),
    })
    const { enrutador } = renderizarApp('/administracion/usuarios/us-1')
    expect(await screen.findByText('La persona la dio al iniciar sesión.')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Leer la versión 2 del aviso' }).getAttribute('href')).toBe('/privacidad?version=2')
    expect(screen.queryByText(/^Todavía no ha autorizado/)).toBeNull()

    await act(() => enrutador.navigate(`/administracion/usuarios/${tecnico.id}`))
    expect(await screen.findByRole('heading', { level: 1, name: tecnico.nombre })).toBeTruthy()
    expect(screen.queryByText('Autorización de datos')).toBeNull()
  })

  it('lo que declaró el técnico no cuenta como autorización de la persona', async () => {
    apiAdmin({ 'GET /api/usuarios/us-1': () => json(cliente({ autorizaciones: [{ versionAviso: 1, fecha: '2026-12-20T15:00:00+00:00', medio: 'declarada_por_tecnico' }] })) })
    renderizarApp('/administracion/usuarios/us-1')
    expect(await screen.findByText(/^Todavía no ha autorizado/)).toBeTruthy()
  })

  it('el enlace de invitación se muestra una vez, se copia y no se guarda en ninguna parte', async () => {
    const enlace = 'http://localhost:5173/invitacion#token-ficticio-de-un-solo-uso'
    const copiar = vi.fn<(texto: string) => Promise<void>>(async () => undefined)
    const api = apiAdmin({
      'GET /api/usuarios/us-1': () => json(cliente()),
      'POST /api/usuarios/us-1/invitacion': () => json({ enlace, expiraEn: '2026-12-23T17:00:00+00:00' }),
    })
    const { usuario } = renderizarApp('/administracion/usuarios/us-1')
    // Después de renderizar: user-event pone su propio portapapeles al prepararse.
    Object.defineProperty(navigator, 'clipboard', { value: { writeText: copiar }, configurable: true })
    onTestFinished(() => {
      Reflect.deleteProperty(navigator, 'clipboard')
    })
    await usuario.click(await screen.findByRole('button', { name: 'Generar enlace de invitación' }))

    const campo = (await screen.findByLabelText('Enlace para Cliente Ficticio')) as HTMLInputElement
    expect(campo.value).toBe(enlace)
    expect(campo.readOnly).toBe(true)
    // 17:00 UTC son las 12:00 en Colombia.
    expect(document.getElementById('enlace-vence')?.textContent).toBe('Vence el 23 de diciembre de 2026, 12:00. No se vuelve a mostrar: si lo pierdes, genera otro.')
    await usuario.click(screen.getByRole('button', { name: 'Copiar enlace' }))
    expect(copiar).toHaveBeenCalledWith(enlace)
    expect(screen.getByRole('button', { name: 'Enlace copiado' })).toBeTruthy()

    // Editar los datos no borra el enlace de la página, y el enlace no llega al borrador ni a ningún almacenamiento.
    api.peticiones.length = 0
    await usuario.type(screen.getByLabelText('Nombre completo'), ' Pérez')
    const guardado = [...Object.values(sessionStorage), ...Object.values(localStorage)].join('\n')
    expect(guardado).not.toContain('token-ficticio')
    expect(screen.getByLabelText('Enlace para Cliente Ficticio')).toBeTruthy()
  })

  it('sin empresa activa no se invita: primero se le asigna una', async () => {
    const api = apiAdmin({
      'GET /api/usuarios/us-1': () => json(cliente({ empresaIds: [cerrada.id] })),
      'PUT /api/usuarios/us-1/membresias/em-2': sinContenido,
    })
    const { usuario } = renderizarApp('/administracion/usuarios/us-1')
    expect(await screen.findByText(/Asígnale al menos una empresa activa antes de invitarlo/)).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Generar enlace de invitación' })).toBeNull()
    expect(screen.getByText('Persona Ficticia')).toBeTruthy()
    expect(screen.getByText(', inactiva')).toBeTruthy()

    // La empresa inactiva no se ofrece para asignar.
    const opciones = within(screen.getByLabelText('Asignar otra empresa')).getAllByRole('option').map((o) => o.textContent)
    expect(opciones).toEqual(['Elige la empresa', 'Papelería de Prueba', 'Taller Ficticio'])
    await usuario.click(screen.getByRole('button', { name: 'Asignar empresa' }))
    expect(screen.getByText('Elige la empresa que quieres asignar.')).toBeTruthy()
    await usuario.selectOptions(screen.getByLabelText('Asignar otra empresa'), 'Taller Ficticio')
    await usuario.click(screen.getByRole('button', { name: 'Asignar empresa' }))

    expect(await screen.findByRole('button', { name: 'Generar enlace de invitación' })).toBeTruthy()
    expect(api.contar('PUT /api/usuarios/us-1/membresias/em-2')).toBe(1)
    expect(screen.getByRole('button', { name: 'Quitar Taller Ficticio' })).toBeTruthy()
  })

  it('quitar una empresa la quita de la lista', async () => {
    const api = apiAdmin({
      'GET /api/usuarios/us-1': () => json(cliente({ empresaIds: [papeleria.id, taller.id] })),
      'DELETE /api/usuarios/us-1/membresias/em-1': sinContenido,
    })
    const { usuario } = renderizarApp('/administracion/usuarios/us-1')
    await usuario.click(await screen.findByRole('button', { name: 'Quitar Papelería de Prueba' }))
    await waitFor(() => expect(screen.queryByRole('button', { name: 'Quitar Papelería de Prueba' })).toBeNull())
    expect(api.contar('DELETE /api/usuarios/us-1/membresias/em-1')).toBe(1)
    expect(screen.getByRole('button', { name: 'Quitar Taller Ficticio' })).toBeTruthy()
  })

  it('edita el nombre y el correo sin tocar la contraseña', async () => {
    const api = apiAdmin({
      'GET /api/usuarios/us-1': () => json(cliente()),
      'PUT /api/usuarios/us-1': () => json(cliente({ nombre: 'Cliente Corregido' })),
    })
    const { usuario } = renderizarApp('/administracion/usuarios/us-1')
    const nombre = await screen.findByLabelText('Nombre completo')
    await usuario.clear(nombre)
    await usuario.type(nombre, 'Cliente Corregido')
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))
    expect(await screen.findByText('Guardaste los cambios de la cuenta.')).toBeTruthy()
    expect(screen.getByRole('heading', { level: 1, name: 'Cliente Corregido' })).toBeTruthy()
    expect(cuerpoDe(api, 'PUT', '/api/usuarios/us-1')).toEqual({ nombre: 'Cliente Corregido', correo: 'cliente@ejemplo.test', activo: true, version: 5, nuevaContrasena: null })
  })

  it('desactiva otra cuenta, pero nunca la propia', async () => {
    const api = apiAdmin({
      'GET /api/usuarios/us-1': () => json(cliente()),
      'DELETE /api/usuarios/us-1': sinContenido,
      [`GET /api/usuarios/${tecnico.id}`]: () => json(tecnico),
    })
    const { usuario, direccion } = renderizarApp('/administracion/usuarios/us-1/desactivar')
    expect(await screen.findByText('Cliente Ficticio no podrá iniciar sesión, y las sesiones que tenga abiertas se cierran.')).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Desactivar cuenta' }))
    await waitFor(() => expect(direccion()).toBe('/administracion/usuarios/us-1'))
    expect(api.contar('DELETE /api/usuarios/us-1')).toBe(1)

    document.body.innerHTML = ''
    apiAdmin({ [`GET /api/usuarios/${tecnico.id}`]: () => json(tecnico) })
    renderizarApp(`/administracion/usuarios/${tecnico.id}`)
    expect(await screen.findByRole('heading', { level: 1, name: 'Técnico de Prueba' })).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Desactivar cuenta' })).toBeNull()
    // El técnico no tiene empresas: no hay sección de empresas.
    expect(screen.queryByRole('region', { name: 'Empresas' })).toBeNull()

    document.body.innerHTML = ''
    const propia = apiAdmin({ [`GET /api/usuarios/${tecnico.id}`]: () => json(tecnico) })
    renderizarApp(`/administracion/usuarios/${tecnico.id}/desactivar`)
    expect(await screen.findByText('No puedes desactivar tu propia cuenta.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Desactivar cuenta' })).toBeNull()
    expect(propia.contar(`DELETE /api/usuarios/${tecnico.id}`)).toBe(0)
  })

  it('reactiva una cuenta inactiva', async () => {
    const api = apiAdmin({
      'GET /api/usuarios/us-1': () => json(cliente({ activo: false })),
      'PUT /api/usuarios/us-1': () => json(cliente()),
    })
    const { usuario } = renderizarApp('/administracion/usuarios/us-1')
    // Inactiva: sin enlace de invitación hasta reactivarla.
    expect(await screen.findByText('Cliente. Inactiva: no puede iniciar sesión.')).toBeTruthy()
    expect(screen.queryByRole('region', { name: 'Enlace de invitación' })).toBeNull()
    await usuario.click(screen.getByRole('button', { name: 'Reactivar cuenta' }))
    expect(await screen.findByRole('button', { name: 'Generar enlace de invitación' })).toBeTruthy()
    expect(cuerpoDe(api, 'PUT', '/api/usuarios/us-1')).toEqual({ nombre: 'Cliente Ficticio', correo: 'cliente@ejemplo.test', activo: true, version: 5, nuevaContrasena: null })
  })
})
