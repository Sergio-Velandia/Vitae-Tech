// Dos personas (o la misma, en el celular y en el computador) editan lo mismo. Quien guarda de último no pisa el cambio del otro
// ni pierde lo que escribió. La API de estas pruebas compara la versión como la de verdad.
import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { conSesion, json, usuarioAdmin, usuarioCliente, type PeticionSimulada } from '../pruebas/apiSimulada.ts'
import { apiDelEquipo, FICHA, RUTA_EQUIPO } from '../pruebas/accionesDePrueba.ts'
import { equipoDePrueba, historialDePrueba, ID_EQUIPO } from '../pruebas/equiposDePrueba.ts'
import { mirarElPaso, renderizarApp } from '../pruebas/renderizar.tsx'
import type { Equipo, Servicio, Usuario } from '../api/tipos.ts'

const TITULO = 'Los datos cambiaron mientras escribías'
const CORRECCIONES = `/api/equipos/${ID_EQUIPO}/correcciones`
const entregado: Equipo = {
  ...equipoDePrueba,
  ultimoServicio: { id: 'e2', numeroOrden: 1, etapa: 'entrega', fecha: '2026-12-02T18:38:00+00:00' },
}
const cambio409 = () => json({ title: 'El equipo cambió', detail: 'Alguien guardó otros cambios.', status: 409, codigo: 'version_desactualizada' }, 409)

/** Un equipo que otra persona cambia con `cambiar`. Lo que se envía con una versión que ya no es la vigente recibe 409. */
function equipoCompartido(accion: string, { usuario = usuarioAdmin, equipo = equipoDePrueba, extra = {} }: { usuario?: Usuario; equipo?: Equipo; extra?: object } = {}) {
  let actual = equipo
  const versiones: unknown[] = []
  const api = apiDelEquipo({
    usuario,
    extra: {
      [RUTA_EQUIPO]: () => json(actual),
      [`POST ${accion}`]: ({ cuerpo, datos }: PeticionSimulada) => {
        const enviado = cuerpo as { versionEquipo?: number; tratamiento?: { versionEquipo: number } } | undefined
        const version = datos ? Number(datos.get('versionEquipo')) : (enviado?.versionEquipo ?? enviado?.tratamiento?.versionEquipo)
        versiones.push(version)
        return version === actual.version ? json({}, 201) : cambio409()
      },
      ...extra,
    },
  })
  return {
    api,
    versiones,
    cambiar: (cambios: Partial<Equipo>) => {
      actual = { ...actual, ...cambios, version: actual.version + 1 }
    },
  }
}

const ficha = (cambios: Partial<NonNullable<Equipo['ficha']>>) => ({ ficha: { ...equipoDePrueba.ficha!, ...cambios } })
const valor = (etiqueta: string | RegExp) => (screen.getByLabelText(etiqueta) as HTMLInputElement).value
const aviso = async () => screen.findByRole('region', { name: TITULO })

type Persona = ReturnType<typeof renderizarApp>['usuario']

async function reescribir(usuario: Persona, etiqueta: string | RegExp, texto: string) {
  const campo = await screen.findByLabelText(etiqueta)
  await usuario.clear(campo)
  await usuario.type(campo, texto)
}

async function hastaElFinal(usuario: Persona, siguientes: RegExp[]) {
  for (const nombre of siguientes) {
    await usuario.click(screen.getByRole('button', { name: nombre }))
    await mirarElPaso()
  }
}

const PASOS_EQUIPO = [/^Siguiente: ficha/, /^Siguiente: más datos/, /^Siguiente: revisa/]

describe('corregir los datos de un equipo que cambió entre tanto', { timeout: 20_000 }, () => {
  it('muestra qué cambió, conserva lo escrito, actualiza lo demás y no reenvía nada solo', async () => {
    const compartido = equipoCompartido(CORRECCIONES)
    const { usuario, direccion } = renderizarApp(`${FICHA}/corregir`)
    await reescribir(usuario, 'Marca', 'Marca Corregida')
    await hastaElFinal(usuario, PASOS_EQUIPO)
    await usuario.type(screen.getByLabelText('Motivo de la corrección'), 'La marca estaba mal escrita.')

    // Otra persona corrige la marca y la RAM.
    compartido.cambiar({ marca: 'Marca Ajena', ...ficha({ ramGb: 32 }) })
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))

    const panel = await aviso()
    await waitFor(() => expect(document.activeElement).toBe(panel))
    const marca = within(panel).getByText('Marca', { selector: 'dt' }).parentElement!
    expect(marca.textContent).toContain('Cuando abriste: ')
    expect(marca.textContent).toContain('Ficticia')
    expect(marca.textContent).toContain('Ajena')
    expect(marca.textContent).toContain('Lo que escribiste: Marca Corregida')
    expect(marca.textContent).toContain('Si guardas, queda lo que escribiste.')
    const ram = within(panel).getByText('RAM').parentElement!
    expect(ram.textContent).toContain('16')
    expect(ram.textContent).toContain('32')
    expect(ram.textContent).toContain('el formulario ya tiene el valor nuevo')
    expect(within(panel).queryByText('Modelo')).toBeNull()

    // Lo escrito sigue; lo que no se tocó tiene el valor nuevo.
    expect(valor('Marca')).toBe('Marca Corregida')
    expect(valor(/RAM/)).toBe('32')
    expect(valor('Motivo de la corrección')).toBe('La marca estaba mal escrita.')
    expect(compartido.versiones).toEqual([7])

    // Al guardar otra vez, va con la versión que ya se vio y sin tocar la RAM del otro.
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(compartido.versiones).toEqual([7, 8])
    const ultimo = compartido.api.peticiones.findLast((p) => p.metodo === 'POST' && p.ruta === CORRECCIONES)!.cuerpo
    expect(ultimo).toMatchObject({ equipo: { identificacion: { marca: 'Marca Corregida' }, ficha: null } })
  })

  it('si la otra persona hizo la misma corrección, no se envía una vacía', async () => {
    const compartido = equipoCompartido(CORRECCIONES)
    const { usuario } = renderizarApp(`${FICHA}/corregir`)
    await reescribir(usuario, 'Marca', 'Marca Corregida')
    await hastaElFinal(usuario, PASOS_EQUIPO)
    await usuario.type(screen.getByLabelText('Motivo de la corrección'), 'La marca estaba mal escrita.')
    compartido.cambiar({ marca: 'Marca Corregida' })
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))
    expect((await aviso()).textContent).toContain('Escribiste lo mismo que ya tiene.')
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))
    await waitFor(() => expect(screen.getAllByText(/No cambiaste nada/).length).toBeGreaterThan(1))
    expect(compartido.versiones).toEqual([7])
  })

  it('un borrador recuperado se envía con la versión con la que empezó, no con la recién cargada', async () => {
    const compartido = equipoCompartido(CORRECCIONES)
    const primera = renderizarApp(`${FICHA}/corregir`)
    await reescribir(primera.usuario, 'Marca', 'Marca Corregida')
    await waitFor(() => expect(Object.keys(sessionStorage)).toHaveLength(1))

    // Se cierra la página, el equipo cambia y se vuelve a abrir.
    await primera.enrutador.navigate('/equipos')
    await screen.findByRole('heading', { level: 1, name: 'Equipos' })
    compartido.cambiar(ficha({ ramGb: 32 }))
    await primera.enrutador.navigate(`${FICHA}/corregir`)
    expect(await screen.findByText('Recuperamos lo que habías escrito en esta pestaña.')).toBeTruthy()
    expect(valor('Marca')).toBe('Marca Corregida')
    await hastaElFinal(primera.usuario, PASOS_EQUIPO)
    await primera.usuario.type(screen.getByLabelText('Motivo de la corrección'), 'La marca estaba mal escrita.')
    await primera.usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))

    expect(within(await aviso()).getByText('RAM')).toBeTruthy()
    expect(compartido.versiones).toEqual([7])
    expect(valor(/RAM/)).toBe('32')
    expect(valor('Marca')).toBe('Marca Corregida')
  })

  it('"Empezar de cero" con un borrador viejo parte de los datos de ahora', async () => {
    const compartido = equipoCompartido(CORRECCIONES)
    const { usuario, enrutador } = renderizarApp(`${FICHA}/corregir`)
    await reescribir(usuario, 'Marca', 'Marca Corregida')
    await enrutador.navigate('/equipos')
    await screen.findByRole('heading', { level: 1, name: 'Equipos' })
    compartido.cambiar({ marca: 'Marca Ajena' })
    await enrutador.navigate(`${FICHA}/corregir`)
    await usuario.click(await screen.findByRole('button', { name: 'Empezar de cero' }))
    expect(valor('Marca')).toBe('Marca Ajena')
    await waitFor(() => expect(Object.keys(sessionStorage)).toEqual([]))
  })

  it('si el equipo ya no se puede ver, deja copiar lo escrito y no ofrece guardar', async () => {
    let visible = true
    equipoCompartido(CORRECCIONES, {
      extra: {
        [RUTA_EQUIPO]: () => (visible ? json(equipoDePrueba) : json({ title: 'No encontrado', status: 404 }, 404)),
        [`POST ${CORRECCIONES}`]: cambio409,
      },
    })
    const { usuario } = renderizarApp(`${FICHA}/corregir`)
    const copiar = vi.spyOn(navigator.clipboard, 'writeText')
    await reescribir(usuario, 'Marca', 'Marca Corregida')
    await hastaElFinal(usuario, PASOS_EQUIPO)
    await usuario.type(screen.getByLabelText('Motivo de la corrección'), 'La marca estaba mal escrita.')
    visible = false
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))
    const panel = await screen.findByRole('region', { name: 'Ya no se puede guardar' })
    expect(panel.textContent).toContain('Tu cuenta ya no tiene acceso a este equipo.')
    expect(screen.queryByRole('button', { name: 'Guardar corrección' })).toBeNull()
    expect(screen.getByRole('link', { name: 'Salir sin guardar' })).toBeTruthy()
    await usuario.click(within(panel).getByRole('button', { name: 'Copiar lo que escribí' }))
    expect(copiar).toHaveBeenCalledWith('Marca Corregida\n\nLa marca estaba mal escrita.')
    expect(await within(panel).findByRole('button', { name: 'Texto copiado' })).toBeTruthy()
  })
})

describe('corregir una etapa que alguien corrigió antes', { timeout: 15_000 }, () => {
  it('compara contra el texto nuevo, no contra el que se cargó', async () => {
    let servicio: Servicio = historialDePrueba.find((e) => e.id === 'e2')!.servicio!
    const compartido = equipoCompartido(CORRECCIONES, { extra: { 'GET /api/servicios/e2': () => json(servicio) } })
    const { usuario, direccion } = renderizarApp(`${FICHA}/servicios/e2/etapas/diagnostico/corregir`)
    await reescribir(usuario, 'Diagnóstico', 'Le falta memoria RAM y limpieza.')
    await hastaElFinal(usuario, [/^Siguiente: revisa/])
    await usuario.type(screen.getByLabelText('Motivo de la corrección'), 'Faltaba la limpieza.')
    servicio = {
      ...servicio,
      etapas: servicio.etapas.map((e) => (e.etapa === 'diagnostico' ? { ...e, solucionPropuesta: 'Ampliar la RAM a 32 GB.' } : e)),
    }
    compartido.cambiar({})
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))
    const panel = await aviso()
    expect(within(panel).getByText('Solución propuesta')).toBeTruthy()
    expect(within(panel).queryByText('Diagnóstico')).toBeNull()
    await usuario.click(screen.getByRole('button', { name: 'Guardar corrección' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    // Sin esto, la segunda corrección habría devuelto la solución anterior en silencio.
    const ultimo = compartido.api.peticiones.findLast((p) => p.ruta === CORRECCIONES)!.cuerpo
    expect(ultimo).toMatchObject({
      versionEquipo: 8,
      etapa: { diagnostico: 'Le falta memoria RAM y limpieza.', solucionPropuesta: 'Ampliar la RAM a 32 GB.' },
    })
  })
})

describe('otras acciones sobre un equipo que cambió', { timeout: 15_000 }, () => {
  it('la foto elegida y su motivo no se pierden', async () => {
    const compartido = equipoCompartido(`/api/equipos/${ID_EQUIPO}/foto`)
    const { usuario, direccion } = renderizarApp(`${FICHA}/foto`)
    await usuario.upload(await screen.findByLabelText('Foto'), new File(['x'], 'equipo.jpg', { type: 'image/jpeg' }))
    await usuario.type(screen.getByLabelText(/Por qué la cambias/), 'La anterior estaba borrosa.')
    compartido.cambiar({})
    await usuario.click(screen.getByRole('button', { name: 'Cambiar foto' }))
    expect((await aviso()).textContent).toContain('pudo ser la foto o algo en la línea de vida')
    await usuario.click(screen.getByRole('button', { name: 'Cambiar foto' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(compartido.versiones).toEqual([7, 8])
    const ultimo = compartido.api.peticiones.findLast((p) => p.metodo === 'POST' && p.ruta.endsWith('/foto'))!.datos!
    expect((ultimo.get('archivo') as File).name).toBe('equipo.jpg')
    expect(ultimo.get('motivo')).toBe('La anterior estaba borrosa.')
  })

  it('dar de baja: muestra que se abrió un servicio y remite al técnico, sin perder el motivo', async () => {
    const compartido = equipoCompartido(`/api/equipos/${ID_EQUIPO}/baja`, { usuario: usuarioCliente, equipo: entregado })
    const { usuario } = renderizarApp(`${FICHA}/baja`)
    await usuario.type(await screen.findByLabelText('Motivo'), 'Se reemplazó por uno nuevo.')
    compartido.cambiar({ ultimoServicio: { id: 'e9', numeroOrden: 9, etapa: 'ingreso', fecha: '2026-12-20T18:38:00+00:00' } })
    await usuario.click(screen.getByRole('button', { name: 'Dar de baja' }))
    expect(await screen.findByRole('region', { name: 'Ya no se puede guardar' })).toBeTruthy()
    expect(valor('Motivo')).toBe('Se reemplazó por uno nuevo.')
    expect(screen.queryByRole('button', { name: 'Dar de baja' })).toBeNull()
  })

  it.each([
    ['sigue en Diagnóstico: conserva lo escrito y deja registrarlo', 'diagnostico', TITULO],
    ['ya tiene su tratamiento: lo explica con el texto a la vista', 'tratamiento', 'Ya no se puede guardar'],
  ] as const)('tratamiento de un servicio que %s', async (_, etapa, titulo) => {
    const compartido = equipoCompartido('/api/servicios/e5/etapas')
    const { usuario } = renderizarApp(`${FICHA}/servicio/etapa`)
    await usuario.type(await screen.findByLabelText('Lo que se hizo'), 'Se cambió la batería.')
    await usuario.type(screen.getByLabelText('Por qué se hizo'), 'Duraba menos de una hora.')
    compartido.cambiar({ ...ficha({ ramGb: 32 }), ultimoServicio: { ...equipoDePrueba.ultimoServicio!, etapa } })
    await usuario.click(screen.getByRole('button', { name: 'Registrar tratamiento' }))
    expect(await screen.findByRole('region', { name: titulo })).toBeTruthy()
    expect(valor('Lo que se hizo')).toBe('Se cambió la batería.')
    expect(screen.queryAllByRole('button', { name: 'Registrar tratamiento' })).toHaveLength(etapa === 'diagnostico' ? 1 : 0)
  })

  it('un 409 por otra razón se dice como siempre, sin hablar de cambios', async () => {
    equipoCompartido(`/api/equipos/${ID_EQUIPO}/baja`, {
      equipo: entregado,
      extra: { [`POST /api/equipos/${ID_EQUIPO}/baja`]: () => json({ title: 'No se puede', detail: 'Explicación de la API.', status: 409 }, 409) },
    })
    const { usuario } = renderizarApp(`${FICHA}/baja`)
    await usuario.type(await screen.findByLabelText('Motivo'), 'Se reemplazó por uno nuevo.')
    await usuario.click(screen.getByRole('button', { name: 'Dar de baja' }))
    expect(await screen.findByText('Explicación de la API.')).toBeTruthy()
    expect(screen.queryByText(TITULO)).toBeNull()
  })

  it('la parte interna muestra la versión de la otra persona junto a lo escrito', async () => {
    const primera = {
      id: 'pi1', eventoId: 'e5', tipoEvento: 'servicio', fechaEvento: '2026-12-18T18:38:00+00:00', numeroOrden: 2, version: 1,
      notas: 'Nota de prueba', precio: 150_000, minutosInvertidos: 60, motivoCambio: null,
      fecha: '2026-12-18T19:00:00+00:00', autorId: usuarioAdmin.id, autorNombre: usuarioAdmin.nombre,
    }
    const versiones = [primera]
    const enviadas: unknown[] = []
    apiDelEquipo({
      usuario: usuarioAdmin,
      extra: {
        'GET /api/eventos/e5/interno': () => json(versiones),
        'POST /api/eventos/e5/interno': ({ cuerpo }) => {
          enviadas.push(cuerpo)
          return (cuerpo as { versionActual: number }).versionActual === versiones.length ? json({}, 201) : cambio409()
        },
      },
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/eventos/e5/interno`)
    await reescribir(usuario, /^Notas/, 'Nota corregida')
    await usuario.type(screen.getByLabelText('Por qué cambia'), 'Faltaba un dato.')
    versiones.push({ ...primera, id: 'pi2', version: 2, precio: 180_000 })
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))
    expect(within(await aviso()).getByText('Precio en pesos')).toBeTruthy()
    expect(valor(/^Notas/)).toBe('Nota corregida')
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviadas.at(-1)).toMatchObject({ versionActual: 2, notas: 'Nota corregida', precio: 180_000 })
  })
})

describe('administración', () => {
  const tecnico = { ...usuarioAdmin }

  it('una empresa que otra persona desactivó no se reactiva al guardar el contacto', async () => {
    let empresa = { id: 'em-2', nombre: 'Taller Ficticio', tipo: 'empresa', contacto: '300 000 0000', activa: true, version: 3 }
    const enviadas: { version: number; activa: boolean }[] = []
    conSesion({
      'GET /api/auth/me': () => json(tecnico),
      'GET /api/empresas': () => json({ elementos: [empresa], pagina: 1, tamano: 100, total: 1 }),
      'GET /api/empresas/em-2': () => json(empresa),
      'PUT /api/empresas/em-2': ({ cuerpo }) => {
        const enviada = cuerpo as (typeof enviadas)[number]
        enviadas.push(enviada)
        return enviada.version === empresa.version ? json(empresa) : cambio409()
      },
    })
    const { usuario, direccion } = renderizarApp('/administracion/empresas/em-2')
    await reescribir(usuario, 'Contacto', '322 222 2222')
    empresa = { ...empresa, activa: false, version: 4 }
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))
    expect(within(await aviso()).getByText('Estado')).toBeTruthy()
    expect(valor('Contacto')).toBe('322 222 2222')
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))
    await waitFor(() => expect(direccion()).toBe('/administracion/empresas'))
    expect(enviadas.at(-1)).toMatchObject({ contacto: '322 222 2222', activa: false, version: 4 })
  })

  it('una cuenta: conserva el nombre escrito, toma el correo nuevo y, tras guardar, sigue con la versión nueva', async () => {
    let cuenta = {
      id: 'us-1', nombre: 'Cliente Ficticio', correo: 'cliente@ejemplo.test', rol: 'cliente', activo: true,
      datosBorradosEn: null, empresaIds: [], tieneContrasena: true, version: 5,
    }
    const versiones: number[] = []
    conSesion({
      'GET /api/auth/me': () => json(tecnico),
      'GET /api/empresas': () => json({ elementos: [], pagina: 1, tamano: 100, total: 0 }),
      'GET /api/usuarios/us-1': () => json(cuenta),
      'PUT /api/usuarios/us-1': ({ cuerpo }) => {
        const { version, nombre, correo } = cuerpo as typeof cuenta
        versiones.push(version)
        if (version !== cuenta.version) return cambio409()
        cuenta = { ...cuenta, nombre, correo, version: version + 1 }
        return json(cuenta)
      },
    })
    const { usuario } = renderizarApp('/administracion/usuarios/us-1')
    await reescribir(usuario, 'Nombre completo', 'Cliente Corregido')
    cuenta = { ...cuenta, correo: 'nuevo@ejemplo.test', version: 6 }
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))
    await aviso()
    expect(valor('Correo')).toBe('nuevo@ejemplo.test')
    expect(valor('Nombre completo')).toBe('Cliente Corregido')
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))
    expect(await screen.findByText('Guardaste los cambios de la cuenta.')).toBeTruthy()
    expect(cuenta).toMatchObject({ nombre: 'Cliente Corregido', correo: 'nuevo@ejemplo.test' })
    // El cambio propio no deja la página con una versión vieja.
    await reescribir(usuario, 'Nombre completo', 'Cliente Otra Vez')
    await usuario.click(screen.getByRole('button', { name: 'Guardar cambios' }))
    await waitFor(() => expect(versiones).toEqual([5, 6, 7]))
  })
})
