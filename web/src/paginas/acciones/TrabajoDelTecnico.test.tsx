import { cleanup, screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it, onTestFinished, vi } from 'vitest'
import { json, usuarioAdmin, usuarioCliente } from '../../pruebas/apiSimulada.ts'
import {
  apiDelEquipo,
  errorDeValidacion,
  FICHA,
  historialEnEtapa,
  historialSinServicioAbierto,
} from '../../pruebas/accionesDePrueba.ts'
import { equipoDePrueba, ID_EQUIPO } from '../../pruebas/equiposDePrueba.ts'
import { renderizarApp } from '../../pruebas/renderizar.tsx'

const pendiente = { ...equipoDePrueba, estado: 'pendiente' as const }
const entregado = {
  ...equipoDePrueba,
  ultimoServicio: { id: 'e2', numeroOrden: 1, etapa: 'entrega' as const, fecha: '2026-12-02T18:38:00+00:00' },
}

/** El cuerpo del POST a `ruta` (la renovación de la sesión también es un POST: se filtra por ruta). */
const enviado = (api: ReturnType<typeof apiDelEquipo>, ruta: string) =>
  api.peticiones.find((p) => p.metodo === 'POST' && p.ruta === ruta)?.cuerpo
const accionesEnviadas = (api: ReturnType<typeof apiDelEquipo>) =>
  api.peticiones.filter((p) => p.metodo === 'POST' && !p.ruta.startsWith('/api/auth/'))

async function abrirFicha() {
  const app = renderizarApp(FICHA)
  await screen.findByRole('heading', { level: 1, name: 'Marca Ficticia Modelo X1' })
  await screen.findByText('5 eventos, del más reciente al más antiguo.')
  return app
}

describe('acciones en la ficha', () => {
  it('el técnico ve la etapa siguiente del servicio en curso, la evidencia, la foto y la orden', async () => {
    apiDelEquipo({ usuario: usuarioAdmin })
    const { usuario } = await abrirFicha()

    const acciones = await screen.findByRole('region', { name: 'Servicio N.º 000002 en curso' })
    expect(within(acciones).getByText('Etapa 2 de 4, Diagnóstico.')).toBeTruthy()
    expect(within(acciones).getByText(/^(Lleva \d+ días?|Ingresó hoy)\.$/)).toBeTruthy()
    expect(within(acciones).getByText('Ingresó el 18 de diciembre de 2026.')).toBeTruthy()
    // La frase que explica la etapa es para el cliente.
    expect(within(acciones).queryByText(/Falta repararla/)).toBeNull()
    expect(within(acciones).getByRole('link', { name: 'Registrar tratamiento' }).getAttribute('href')).toBe(`${FICHA}/servicio/etapa`)
    expect(screen.getByRole('link', { name: 'Cambiar foto' }).getAttribute('href')).toBe(`${FICHA}/foto`)
    // La orden de un servicio ya entregado, en su detalle.
    expect(screen.getAllByRole('button', { name: 'Imprimir orden' })).toHaveLength(1)
    await usuario.click(screen.getByRole('button', { name: 'Servicio N.º 000001' }))
    expect(screen.getAllByRole('button', { name: 'Imprimir orden' })).toHaveLength(2)
    // Agregar evidencia va arriba, junto a la etapa siguiente, y solo ahí.
    const evidencia = within(acciones).getByRole('link', { name: 'Agregar evidencia' })
    expect(evidencia.getAttribute('href')).toBe(`${FICHA}/servicios/e5/evidencia`)
    expect(screen.getAllByRole('link', { name: 'Agregar evidencia' })).toHaveLength(1)
    expect(screen.getByRole('link', { name: 'Dar de baja el equipo' }).getAttribute('href')).toBe(`${FICHA}/baja`)
  })

  it('sin servicio en curso, el técnico puede abrir uno', async () => {
    apiDelEquipo({
      usuario: usuarioAdmin,
      equipo: entregado,
      historial: historialSinServicioAbierto,
    })
    renderizarApp(FICHA)
    const acciones = await screen.findByRole('region', { name: 'Servicio' })
    expect(await within(acciones).findByRole('link', { name: 'Abrir servicio' })).toBeTruthy()
  })

  it('el técnico termina el servicio de un equipo que dio de baja', async () => {
    apiDelEquipo({ usuario: usuarioAdmin, equipo: { ...equipoDePrueba, estado: 'de_baja' } })
    const { usuario } = await abrirFicha()
    expect(screen.getByRole('link', { name: 'Agregar evidencia' })).toBeTruthy()
    const acciones = screen.getByRole('region', { name: 'Servicio N.º 000002 en curso' })
    await usuario.click(within(acciones).getByRole('link', { name: 'Registrar tratamiento' }))
    expect(await screen.findByLabelText('Lo que se hizo')).toBeTruthy()
  })

  it('un equipo de baja con su servicio entregado no ofrece abrir otro', async () => {
    apiDelEquipo({ usuario: usuarioAdmin, equipo: { ...entregado, estado: 'de_baja' }, historial: historialSinServicioAbierto })
    renderizarApp(FICHA)
    expect(await screen.findByText('Servicio N.º 000001')).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Abrir servicio' })).toBeNull()
  })

  it('un equipo pendiente se confirma o se rechaza, sin etiqueta ni foto', async () => {
    apiDelEquipo({ usuario: usuarioAdmin, equipo: pendiente })
    await abrirFicha()
    const acciones = screen.getByRole('region', { name: 'Por revisar' })
    expect(within(acciones).getByRole('link', { name: 'Confirmar equipo' }).getAttribute('href')).toBe(`${FICHA}/confirmar`)
    expect(within(acciones).getByRole('link', { name: 'Rechazar registro' }).getAttribute('href')).toBe(`${FICHA}/rechazar`)
    expect(screen.queryByRole('link', { name: /foto/i })).toBeNull()
  })

  it('el cliente solo imprime la orden: ninguna acción del técnico, ni la baja con un servicio abierto', async () => {
    const api = apiDelEquipo({ usuario: usuarioCliente })
    const { usuario } = await abrirFicha()
    await usuario.click(screen.getByRole('button', { name: 'Servicio N.º 000001' }))

    expect(screen.getAllByRole('button', { name: 'Imprimir orden' })).toHaveLength(2)
    // Los días que lleva el servicio son del técnico.
    expect(document.body.textContent).not.toMatch(/Lleva \d|Ingresó hoy/)
    expect(screen.queryByRole('link', { name: 'Dar de baja el equipo' })).toBeNull()
    expect(screen.getByText(/El técnico está trabajando en este equipo. Habla con él/)).toBeTruthy()
    for (const nombre of [/Registrar/, /Abrir servicio/, /Confirmar/, /foto/i, /evidencia/i, /parte interna/i]) {
      expect(screen.queryByRole('link', { name: nombre })).toBeNull()
    }
    expect(screen.queryByText('¿Qué copias?')).toBeNull()
    // También ve arriba el servicio en curso, con el enlace a su lugar en la línea de vida.
    const enCurso = screen.getByRole('region', { name: 'Servicio N.º 000002 en curso' })
    expect(within(enCurso).getByText('Etapa 2 de 4, Diagnóstico.')).toBeTruthy()
    expect(within(enCurso).getByText('El técnico ya encontró la falla. Falta repararla.')).toBeTruthy()
    const destino = within(enCurso).getByRole('link', { name: 'Ver el servicio' }).getAttribute('href')!
    expect(document.querySelector(destino)?.textContent).toContain('La batería dura menos de una hora.')
    // El cliente no busca el servicio en curso: solo pide la primera página del historial, una vez.
    expect(api.contar(`GET /api/equipos/${ID_EQUIPO}/historial`)).toBe(1)
  })

  it('muestra el aviso de lo que se acaba de hacer al volver de una acción', async () => {
    apiDelEquipo({
      usuario: usuarioAdmin,
      extra: { 'POST /api/servicios/e5/etapas': () => json({}, 201) },
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/servicio/etapa`)
    await usuario.type(await screen.findByLabelText('Lo que se hizo'), 'Se reemplazó la batería.')
    await usuario.type(screen.getByLabelText('Por qué se hizo'), 'Conservaba el 41 % de su capacidad.')
    await usuario.click(screen.getByRole('button', { name: 'Registrar tratamiento' }))

    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(await screen.findByText('Registraste el tratamiento. El servicio pasó a la etapa Tratamiento.')).toBeTruthy()
  })
})

describe('imprimir la orden', () => {
  it('abre el PDF de la copia del cliente en una pestaña nueva, pedido con el token', async () => {
    const pestana = { closed: false, close: vi.fn<() => void>(), location: { href: '' } }
    const abrir = vi.spyOn(window, 'open').mockReturnValue(pestana as unknown as Window)
    const api = apiDelEquipo({
      usuario: usuarioCliente,
      extra: {
        'GET /api/servicios/e5/orden.pdf': () =>
          new Response('%PDF-1.7', { headers: { 'Content-Type': 'application/pdf', 'Content-Disposition': 'attachment; filename=orden-000002.pdf' } }),
      },
    })
    const { usuario } = await abrirFicha()

    const servicio = screen.getByRole('article', { name: 'Servicio N.º 000002' })
    await usuario.click(within(servicio).getByRole('button', { name: 'Imprimir orden' }))

    await waitFor(() => expect(pestana.location.href).toMatch(/^blob:/))
    expect(abrir).toHaveBeenCalledWith('', '_blank')
    const peticion = api.peticiones.find((p) => p.ruta === '/api/servicios/e5/orden.pdf')
    expect(peticion?.parametros.get('copias')).toBe('cliente')
    expect(peticion?.cabeceras.get('Authorization')).toMatch(/^Bearer /)
  })

  it('sin visor de PDF (Chrome en Android) lo descarga, y si falla cierra la pestaña y lo dice', async () => {
    Object.defineProperty(navigator, 'pdfViewerEnabled', { value: false, configurable: true })
    onTestFinished(() => {
      Reflect.deleteProperty(navigator, 'pdfViewerEnabled')
    })
    const abrir = vi.spyOn(window, 'open')
    const descargas: string[] = []
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      descargas.push(this.download)
    })
    let falla = false
    apiDelEquipo({
      usuario: usuarioAdmin,
      extra: {
        'GET /api/servicios/e5/orden.pdf': (p) =>
          falla
            ? new Response('', { status: 504 })
            : new Response('%PDF-1.7', {
                headers: {
                  'Content-Type': 'application/pdf',
                  'Content-Disposition': `attachment; filename=orden-000002${p.parametros.get('copias') === 'todas' ? '-tres-copias' : ''}.pdf`,
                },
              }),
      },
    })
    const { usuario } = await abrirFicha()
    const servicio = screen.getByRole('article', { name: 'Servicio N.º 000002' })

    await usuario.click(within(servicio).getByRole('button', { name: 'Imprimir orden' }))
    await usuario.click(within(servicio).getByRole('button', { name: 'Cliente, técnico y archivo' }))
    await waitFor(() => expect(descargas).toEqual(['orden-000002-tres-copias.pdf']))
    expect(abrir).not.toHaveBeenCalled()

    falla = true
    await usuario.click(within(servicio).getByRole('button', { name: 'Imprimir orden' }))
    await usuario.click(within(servicio).getByRole('button', { name: 'Solo la del cliente' }))
    expect(await within(servicio).findByText(/No se abrió la orden porque no hubo respuesta del servidor/)).toBeTruthy()
  })
})

describe('etapas del servicio', () => {
  it('registra el diagnóstico y valida antes de enviar', async () => {
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      historial: historialEnEtapa('ingreso'),
      extra: { 'POST /api/servicios/e5/etapas': () => json({}, 201) },
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/servicio/etapa`)
    expect(await screen.findByRole('heading', { level: 2, name: 'Diagnóstico' })).toBeTruthy()

    await usuario.click(screen.getByRole('button', { name: 'Registrar diagnóstico' }))
    const diagnostico = screen.getByLabelText('Diagnóstico')
    expect(diagnostico.getAttribute('aria-invalid')).toBe('true')
    await waitFor(() => expect(document.activeElement).toBe(diagnostico))
    expect(api.contar('POST /api/servicios/e5/etapas')).toBe(0)

    await usuario.type(diagnostico, 'La batería conserva el 41 % de su capacidad.')
    await usuario.type(screen.getByLabelText('Solución propuesta'), 'Reemplazar la batería.')
    await usuario.click(screen.getByRole('button', { name: 'Registrar diagnóstico' }))

    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, '/api/servicios/e5/etapas')).toEqual({
      diagnostico: {
        diagnostico: 'La batería conserva el 41 % de su capacidad.',
        solucionPropuesta: 'Reemplazar la batería.',
        observacion: null,
      },
    })
  })

  it('un error de la API en un campo queda junto a ese campo', async () => {
    apiDelEquipo({
      usuario: usuarioAdmin,
      historial: historialEnEtapa('ingreso'),
      extra: {
        'POST /api/servicios/e5/etapas': () =>
          errorDeValidacion({ 'Diagnostico.Diagnostico': ['No escribas contraseñas ni claves de licencia.'] }),
      },
    })
    const { usuario } = renderizarApp(`${FICHA}/servicio/etapa`)
    await usuario.type(await screen.findByLabelText('Diagnóstico'), 'Clave: 1234-5678')
    await usuario.type(screen.getByLabelText('Solución propuesta'), 'Cambiarla.')
    await usuario.click(screen.getByRole('button', { name: 'Registrar diagnóstico' }))

    const campo = screen.getByLabelText('Diagnóstico')
    await waitFor(() => expect(campo.getAttribute('aria-invalid')).toBe('true'))
    expect(document.getElementById(campo.getAttribute('aria-describedby')!.split(' ').at(-1)!)?.textContent).toContain(
      'No escribas contraseñas ni claves de licencia.',
    )
  })

  it('el tratamiento envía sus cambios de componente con el campo de la ficha', async () => {
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      extra: {
        'POST /api/servicios/e5/etapas': () => json({}, 201),
        'GET /api/equipos': () =>
          json({
            elementos: [
              equipoDePrueba,
              { ...equipoDePrueba, id: 'donante', codigoQr: 'VT-DONA0001', estado: 'de_baja' },
              { ...equipoDePrueba, id: 'sin-revisar', codigoQr: 'VT-PEND0001', estado: 'pendiente' },
            ],
            pagina: 1,
            tamano: 100,
            total: 3,
          }),
      },
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/servicio/etapa`)
    await usuario.type(await screen.findByLabelText('Lo que se hizo'), 'Se amplió la memoria.')
    await usuario.type(screen.getByLabelText('Por qué se hizo'), 'El equipo se quedaba sin memoria.')
    await usuario.click(screen.getByRole('button', { name: 'Agregar cambio de componente' }))

    const cambio = screen.getByRole('region', { name: 'Cambio 1' })
    await waitFor(() => expect(document.activeElement).toBe(within(cambio).getByLabelText('Componente')))
    // La clase va a la vista, en hardware; lo demás se abre, y dice qué va a pasar si no se toca.
    const mas = within(cambio).getByRole('button', { name: 'Más datos No cambia la ficha.' })
    expect(mas.getAttribute('aria-expanded')).toBe('false')
    expect((within(cambio).getByRole('radio', { name: 'Hardware' }) as HTMLInputElement).checked).toBe(true)
    expect(within(cambio).getByRole('radio', { name: 'Software' })).toBeTruthy()
    await usuario.click(mas)
    // Un programa no se mueve entre equipos: la pregunta solo sale con el hardware.
    await usuario.click(within(cambio).getByLabelText('Software'))
    expect(within(cambio).queryByLabelText(/La pieza nueva salió de/)).toBeNull()
    await usuario.click(within(cambio).getByLabelText('Hardware'))
    const origen = within(cambio).getByLabelText(/La pieza nueva salió de/)
    // Ni el mismo equipo ni uno sin confirmar.
    expect(within(origen).getAllByRole('option').map((o) => o.textContent)).toEqual([
      'Ningún otro equipo',
      'VT-DONA0001, Marca Ficticia Modelo X1',
    ])
    await usuario.selectOptions(origen, 'donante')
    await usuario.type(within(cambio).getByLabelText('Componente'), 'Memoria RAM')
    await usuario.type(within(cambio).getByLabelText('Lo que había'), '8 GB')
    await usuario.type(within(cambio).getByLabelText('Lo que quedó'), '16 GB')
    await usuario.selectOptions(within(cambio).getByLabelText(/Actualizar la ficha/), 'ram_gb')
    await usuario.type(within(cambio).getByLabelText(/en la ficha$/), 'muchos')
    await usuario.click(mas)
    expect(mas.textContent).toContain('Actualiza RAM en la ficha. La pieza salió de VT-DONA0001.')
    expect(mas.getAttribute('aria-expanded')).toBe('false')
    await usuario.click(screen.getByRole('button', { name: 'Registrar tratamiento' }))
    expect(api.contar('POST /api/servicios/e5/etapas')).toBe(0)
    // Un error escondido abre "Más datos" y recibe el foco.
    expect(mas.getAttribute('aria-expanded')).toBe('true')
    await waitFor(() => expect(document.activeElement).toBe(within(cambio).getByLabelText(/en la ficha$/)))

    await usuario.clear(within(cambio).getByLabelText(/en la ficha$/))
    await usuario.type(within(cambio).getByLabelText(/en la ficha$/), '16')
    await usuario.click(screen.getByRole('button', { name: 'Registrar tratamiento' }))

    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, '/api/servicios/e5/etapas')).toEqual({
      tratamiento: {
        versionEquipo: equipoDePrueba.version,
        loQueSeHizo: 'Se amplió la memoria.',
        motivo: 'El equipo se quedaba sin memoria.',
        observacion: null,
        cambios: [
          {
            clase: 'hardware',
            componente: 'Memoria RAM',
            antes: '8 GB',
            despues: '16 GB',
            campoFicha: 'ram_gb',
            valorFicha: '16',
            equipoOrigenId: 'donante',
            equipoDestinoId: null,
          },
        ],
      },
    })
  })

  it('después del tratamiento solo queda la entrega', async () => {
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      historial: historialEnEtapa('tratamiento'),
      extra: { 'POST /api/servicios/e5/etapas': () => json({}, 201) },
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/servicio/etapa`)
    expect(await screen.findByRole('heading', { level: 2, name: 'Entrega' })).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Registrar entrega' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, '/api/servicios/e5/etapas')).toEqual({ entrega: { observacion: null } })
  })

  it('sin servicio en curso no hay etapa que registrar', async () => {
    apiDelEquipo({ usuario: usuarioAdmin, equipo: entregado })
    renderizarApp(`${FICHA}/servicio/etapa`)
    expect(await screen.findByText('Este equipo no tiene un servicio en curso. Ábrelo desde la ficha.')).toBeTruthy()
  })
})

describe('acciones de un texto', () => {
  it.each([
    ['confirmar', 'Confirmar equipo', 'Lo que busca el cliente', 'confirmacion', { loQueBuscaCliente: 'Revisar la batería.' }],
    ['rechazar', 'Rechazar registro', 'Motivo', 'rechazo', { motivo: 'Equipo registrado dos veces.' }],
  ] as const)('%s un equipo pendiente', async (ruta, boton, etiqueta, destino, cuerpo) => {
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      equipo: pendiente,
      extra: { [`POST /api/equipos/${ID_EQUIPO}/${destino}`]: () => json({}, 200) },
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/${ruta}`)
    await usuario.type(await screen.findByLabelText(etiqueta), Object.values(cuerpo)[0]!)
    await usuario.click(screen.getByRole('button', { name: boton }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, `/api/equipos/${ID_EQUIPO}/${destino}`)).toEqual({ ...cuerpo, versionEquipo: equipoDePrueba.version })
  })

  it('un equipo que ya no está pendiente no se confirma', async () => {
    apiDelEquipo({ usuario: usuarioAdmin })
    renderizarApp(`${FICHA}/confirmar`)
    expect(await screen.findByText(/Este equipo ya no está pendiente de revisión/)).toBeTruthy()
    expect(screen.queryByLabelText('Lo que busca el cliente')).toBeNull()
  })

  it('con un servicio abierto, la página de baja remite al cliente al técnico y al técnico le avisa', async () => {
    apiDelEquipo({ usuario: usuarioCliente })
    renderizarApp(`${FICHA}/baja`)
    expect(await screen.findByText(/Habla con él para terminar el servicio/)).toBeTruthy()
    expect(screen.queryByLabelText('Motivo')).toBeNull()
    cleanup()

    apiDelEquipo({ usuario: usuarioAdmin })
    renderizarApp(`${FICHA}/baja`)
    expect(await screen.findByText(/podrás terminarlo después, desde su ficha/)).toBeTruthy()
    expect(screen.getByLabelText('Motivo')).toBeTruthy()
  })

  it('el cliente da de baja su equipo con un motivo', async () => {
    const api = apiDelEquipo({
      usuario: usuarioCliente,
      equipo: entregado,
      extra: { [`POST /api/equipos/${ID_EQUIPO}/baja`]: () => json({}, 200) },
    })
    const { usuario, direccion } = renderizarApp(`${FICHA}/baja`)
    await usuario.type(await screen.findByLabelText('Motivo'), 'Se reemplazó por uno nuevo.')
    // Una acción delicada lleva su icono: no se confunde con las demás.
    expect(screen.getByRole('button', { name: 'Dar de baja' }).querySelector('svg')).toBeTruthy()
    await usuario.click(screen.getByRole('button', { name: 'Dar de baja' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, `/api/equipos/${ID_EQUIPO}/baja`)).toEqual({ motivo: 'Se reemplazó por uno nuevo.', versionEquipo: equipoDePrueba.version })
    expect(await screen.findByText('El equipo quedó de baja.')).toBeTruthy()
  })

  it.each(['confirmar', 'rechazar', 'servicio', 'servicio/etapa', 'foto', 'servicios/e5/evidencia', 'eventos/e5/interno'])(
    'el cliente no puede abrir /%s: la página no existe para él',
    async (ruta) => {
      const api = apiDelEquipo({ usuario: usuarioCliente, equipo: pendiente })
      renderizarApp(`${FICHA}/${ruta}`)
      expect(await screen.findByText('Esta página no existe')).toBeTruthy()
      expect(api.peticiones.filter((p) => p.ruta.includes('/interno'))).toEqual([])
      expect(accionesEnviadas(api)).toEqual([])
    },
  )

  it('abrir servicio: el borrador queda en la pestaña y se borra al enviar', async () => {
    const api = apiDelEquipo({
      usuario: usuarioAdmin,
      historial: historialSinServicioAbierto,
      extra: { [`POST /api/equipos/${ID_EQUIPO}/servicios`]: () => json({}, 201) },
    })
    const primera = renderizarApp(`${FICHA}/servicio`)
    await primera.usuario.type(await screen.findByLabelText('Lo que busca el cliente'), 'No enciende')
    await waitFor(() => expect(Object.keys(sessionStorage)).toHaveLength(1))

    // Otra visita en la misma pestaña recupera lo escrito.
    document.body.innerHTML = ''
    const { usuario, direccion } = renderizarApp(`${FICHA}/servicio`)
    const campo = (await screen.findByLabelText('Lo que busca el cliente')) as HTMLTextAreaElement
    expect(campo.value).toBe('No enciende')
    expect(screen.getByText('Recuperamos lo que habías escrito en esta pestaña.')).toBeTruthy()

    await usuario.type(campo, ' desde ayer.')
    await usuario.click(screen.getByRole('button', { name: 'Abrir servicio' }))
    await waitFor(() => expect(direccion()).toBe(FICHA))
    expect(enviado(api, `/api/equipos/${ID_EQUIPO}/servicios`)).toEqual({ loQueBuscaCliente: 'No enciende desde ayer.' })
    expect(Object.keys(sessionStorage)).toEqual([])
  })
})
