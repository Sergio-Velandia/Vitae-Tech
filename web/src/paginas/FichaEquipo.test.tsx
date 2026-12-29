import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { EventoHistorial, Usuario } from '../api/tipos.ts'
import { archivo, conSesion, json, usuarioAdmin, usuarioCliente, type PeticionSimulada } from '../pruebas/apiSimulada.ts'
import {
  equipoDePrueba,
  historialDePrueba,
  ID_EQUIPO,
  ID_EVIDENCIA_IMAGEN,
  ID_EVIDENCIA_PDF,
  pagina,
} from '../pruebas/equiposDePrueba.ts'
import { renderizarApp } from '../pruebas/renderizar.tsx'
import { urlsBlob } from '../pruebas/urlsBlob.ts'

const RUTA_EQUIPO = `GET /api/equipos/codigo/${equipoDePrueba.codigoQr}`

/** La API de la ficha completa. `extra` reemplaza o agrega rutas. */
function apiDeLaFicha(extra: Parameters<typeof conSesion>[0] = {}) {
  return conSesion({
    [RUTA_EQUIPO]: () => json(equipoDePrueba),
    [`GET /api/equipos/${ID_EQUIPO}/etiqueta`]: () => archivo('<svg xmlns="http://www.w3.org/2000/svg"/>', 'image/svg+xml'),
    [`GET /api/equipos/${ID_EQUIPO}/foto`]: () => archivo('jpeg', 'image/jpeg'),
    [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina(historialDePrueba)),
    [`GET /api/equipos/${ID_EQUIPO}/historial.pdf`]: () =>
      archivo('%PDF-1.7', 'application/pdf', `historial-${equipoDePrueba.codigoQr}.pdf`),
    [`GET /api/evidencias/${ID_EVIDENCIA_IMAGEN}/contenido`]: () => archivo('jpeg', 'image/jpeg'),
    [`GET /api/evidencias/${ID_EVIDENCIA_PDF}/contenido`]: () =>
      archivo('%PDF-1.7', 'application/pdf', `evidencia-${ID_EVIDENCIA_PDF}.pdf`),
    ...extra,
  })
}

async function abrirFicha(ruta = `/equipos/${equipoDePrueba.codigoQr}`) {
  const app = renderizarApp(ruta)
  await screen.findByRole('heading', { level: 1, name: 'Marca Ficticia Modelo X1' })
  await screen.findByText('5 eventos, del más reciente al más antiguo.')
  return app
}

/** Las descargas terminan en el clic de un enlace temporal: se intercepta para leer el nombre sin navegar. */
function interceptarDescargas() {
  const nombres: string[] = []
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
    nombres.push(this.download)
  })
  return nombres
}

const conToken = (peticion: PeticionSimulada | undefined) => peticion?.cabeceras.get('Authorization')?.startsWith('Bearer ')

describe('ficha del equipo', () => {
  it('la ruta del QR acepta el código en minúsculas y lo pide en mayúsculas', async () => {
    const api = apiDeLaFicha()
    await abrirFicha(`/equipos/${equipoDePrueba.codigoQr.toLowerCase()}`)
    expect(api.contar(RUTA_EQUIPO)).toBe(1)
  })

  it('muestra los datos, la ficha técnica y el foco va al título al llegar desde la lista', async () => {
    conSesion({
      'GET /api/equipos': () => json(pagina([equipoDePrueba], 1, 1, 20)),
      [RUTA_EQUIPO]: () => json(equipoDePrueba),
      [`GET /api/equipos/${ID_EQUIPO}/etiqueta`]: () => archivo('<svg/>', 'image/svg+xml'),
      [`GET /api/equipos/${ID_EQUIPO}/foto`]: () => archivo('jpeg', 'image/jpeg'),
      [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina(historialDePrueba)),
    })
    const { usuario } = renderizarApp('/equipos')
    await usuario.click(await screen.findByRole('link', { name: /VT-PRUE0001/ }))

    const titulo = await screen.findByRole('heading', { level: 1, name: 'Marca Ficticia Modelo X1' })
    await waitFor(() => expect(document.activeElement).toBe(titulo))
    const datos = screen.getByRole('region', { name: 'Datos del equipo' })
    expect(within(datos).getByText('SN-PRUE-0001')).toBeTruthy()
    expect(within(datos).getByText('20 de noviembre de 2026')).toBeTruthy()
    // Sin código interno: el dato vacío no aparece.
    expect(within(datos).queryByText('Código interno')).toBeNull()
    const ficha = screen.getByRole('region', { name: 'Ficha técnica' })
    expect(within(ficha).getByText('512 GB NVMe')).toBeTruthy()
    expect(within(ficha).getByText('Sistema de prueba 24H2')).toBeTruthy()
    expect(within(ficha).getByText('15 de marzo de 2025')).toBeTruthy()
    expect(document.title).toBe('VT-PRUE0001, Marca Ficticia Modelo X1 – Vitae Tech')
  })

  it('la etiqueta y la foto llegan con el token y se muestran con URL blob:, nunca con la URL de la API', async () => {
    const api = apiDeLaFicha()
    await abrirFicha()

    const etiqueta = await screen.findByRole('img', { name: /Etiqueta de activo con el código QR de VT-PRUE0001/ })
    const foto = await screen.findByRole('img', { name: 'Foto del equipo Marca Ficticia Modelo X1.' })
    for (const imagen of [etiqueta, foto]) expect(imagen.getAttribute('src')).toMatch(/^blob:/)
    for (const imagen of document.querySelectorAll('img')) expect(imagen.getAttribute('src')).not.toContain('/api/')

    expect(conToken(api.peticiones.find((p) => p.ruta.endsWith('/etiqueta')))).toBe(true)
    expect(conToken(api.peticiones.find((p) => p.ruta.endsWith('/foto')))).toBe(true)
  })

  it('libera las URL blob: al salir de la ficha', async () => {
    apiDeLaFicha()
    const { usuario } = await abrirFicha()
    await screen.findByRole('img', { name: /Etiqueta de activo/ })
    await screen.findByRole('img', { name: /Foto del equipo/ })

    await usuario.click(screen.getByRole('link', { name: 'Lista de equipos' }))
    await screen.findByRole('heading', { level: 1, name: 'Equipos' })

    expect(urlsBlob.creadas).toHaveLength(2)
    expect([...urlsBlob.liberadas].sort()).toEqual([...urlsBlob.creadas].sort())
  })

  it('un equipo pendiente no pide la etiqueta ni la foto que no tiene', async () => {
    const api = apiDeLaFicha({ [RUTA_EQUIPO]: () => json({ ...equipoDePrueba, estado: 'pendiente', tieneFoto: false }) })
    await abrirFicha()

    expect(screen.getByText('La etiqueta aparece cuando el técnico revise y confirme el registro del equipo.')).toBeTruthy()
    expect(screen.getByText('El técnico todavía no ha subido una foto de este equipo.')).toBeTruthy()
    expect(api.peticiones.some((p) => p.ruta.endsWith('/etiqueta') || p.ruta.endsWith('/foto'))).toBe(false)
  })

  it.each([
    ['pendiente', false],
    ['rechazado', false],
    ['de_baja', true],
  ] as const)('con el equipo en %s, el botón del PDF se ve: %s', async (estado, seVe) => {
    apiDeLaFicha({ [RUTA_EQUIPO]: () => json({ ...equipoDePrueba, estado, tieneFoto: false }) })
    await abrirFicha()
    expect(screen.queryByRole('button', { name: 'Descargar historial en PDF' }) !== null).toBe(seVe)
  })

  it.each([
    ['equipoOrigenCodigo', 'Pieza que salió de este equipo', '16 GB', '8 GB'],
    ['equipoDestinoCodigo', 'Pieza que llegó de otro equipo', '8 GB', '16 GB'],
  ] as const)('una pieza movida en otro equipo sale aquí (%s) y se corrige allá', async (extremo, titulo, pieza, ajena) => {
    const cambio = historialDePrueba.find((e) => e.id === 'e3')!
    const movida = { ...cambio, cambio: { ...cambio.cambio!, equipoCodigo: 'VT-OTRO0001', [extremo]: 'VT-PRUE0001' } }
    apiDeLaFicha({
      'GET /api/auth/me': () => json(usuarioAdmin),
      [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json({ elementos: [movida], pagina: 1, tamano: 100, total: 1 }),
    })
    const { usuario } = renderizarApp(`/equipos/${equipoDePrueba.codigoQr}`)

    await usuario.click(await screen.findByRole('button', { name: titulo }))
    const evento = within(screen.getByRole('article', { name: titulo }))
    expect(evento.getByRole('link', { name: 'VT-OTRO0001' }).getAttribute('href')).toBe('/equipos/VT-OTRO0001')
    expect(evento.getByText(pieza)).toBeTruthy()
    expect(evento.queryByText(ajena)).toBeNull()
    expect(evento.queryByRole('link', { name: 'Corregir este cambio' })).toBeNull()
  })

  it('un código que no existe o de otra empresa (404) dice que no se encontró, sin distinguir', async () => {
    conSesion({ 'GET /api/equipos/codigo/VT-AJEN0001': () => json({ title: 'Equipo no encontrado', status: 404 }, 404) })
    renderizarApp('/equipos/VT-AJEN0001')

    expect(await screen.findByRole('heading', { level: 1, name: 'Equipo no encontrado' })).toBeTruthy()
    expect(screen.getByText('VT-AJEN0001')).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Ir a la lista de equipos' })).toBeTruthy()
  })

  it('sin respuesta de la API muestra sin conexión y reintenta', async () => {
    let caida = true
    conSesion({
      [RUTA_EQUIPO]: () => (caida ? new Response('', { status: 502 }) : json(equipoDePrueba)),
      [`GET /api/equipos/${ID_EQUIPO}/etiqueta`]: () => archivo('<svg/>', 'image/svg+xml'),
      [`GET /api/equipos/${ID_EQUIPO}/foto`]: () => archivo('jpeg', 'image/jpeg'),
      [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina(historialDePrueba)),
    })
    const { usuario } = renderizarApp(`/equipos/${equipoDePrueba.codigoQr}`)

    await screen.findByRole('heading', { level: 1, name: 'Sin conexión con el servidor' })
    caida = false
    await usuario.click(screen.getByRole('button', { name: 'Reintentar' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Marca Ficticia Modelo X1' })).toBeTruthy()
  })

  describe('línea de vida', () => {
    it('lista todos los eventos en orden con su fecha en hora de Colombia', async () => {
      apiDeLaFicha()
      await abrirFicha()

      const linea = screen.getByRole('region', { name: 'Línea de vida' })
      const titulos = within(linea).getAllByRole('heading', { level: 3 }).map((h) => h.textContent)
      expect(titulos).toEqual(['Servicio N.º 000002', 'Corrección', 'Cambio de componente', 'Servicio N.º 000001', 'Alta'])
      expect(within(linea).getByText('20 de noviembre de 2026, 13:38')).toBeTruthy()
    })

    it('el mes solo se escribe cuando cambia, y la fecha completa sigue para los lectores de pantalla', async () => {
      const deOtroAnio = { ...historialDePrueba.at(-1)!, id: 'viejo', fecha: '2025-11-20T18:38:00+00:00' }
      apiDeLaFicha({ [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina([...historialDePrueba, deOtroAnio])) })
      renderizarApp(`/equipos/${equipoDePrueba.codigoQr}`)
      await screen.findByText('6 eventos, del más reciente al más antiguo.')
      const fechas = screen.getAllByRole('article').map((a) => a.querySelector('time')!)
      expect(fechas.map((f) => f.querySelector('[aria-hidden]')?.textContent)).toEqual([
        '18dic 2026', '03', '01', '30nov 2026', '20', '20nov 2025',
      ])
      expect(fechas[1]!.querySelector('.sr-only')?.textContent).toBe('3 de diciembre de 2026, 13:38')
      expect(fechas[1]!.getAttribute('dateTime')).toBe('2026-12-03T18:38:00+00:00')
    })

    it('cada tipo de evento tiene su icono, su título y un resumen; el detalle se abre al tocarlo', async () => {
      const [servicio, correccion, cambio, , alta] = historialDePrueba as [EventoHistorial, EventoHistorial, EventoHistorial, EventoHistorial, EventoHistorial]
      const foto = {
        ...correccion,
        id: 'foto',
        correccion: { ...correccion.correccion!, objetivo: 'equipo' as const, versionAnterior: { ficha: { fotoAdjuntoId: null } }, versionNueva: { ficha: { fotoAdjuntoId: 'f' } } },
      }
      const eventos = [
        { ...alta, id: 'baja', tipo: 'baja' as const, motivo: 'Se reemplazó.' }, foto, servicio, correccion, cambio,
        { ...alta, id: 'conf', tipo: 'confirmacion' as const }, { ...alta, id: 'rech', tipo: 'rechazo' as const, motivo: 'Está repetido.' },
        { ...alta, rolAutor: 'cliente' as const },
      ]
      apiDeLaFicha({ [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina(eventos)) })
      const { usuario } = renderizarApp(`/equipos/${equipoDePrueba.codigoQr}`)
      await screen.findByText('8 eventos, del más reciente al más antiguo.')

      const articulos = screen.getAllByRole('article')
      expect(articulos.map((a) => [a.querySelector('h3')?.textContent, a.querySelector('h3 + p')?.textContent])).toEqual([
        ['Baja', 'Se reemplazó.'],
        ['Foto agregada', 'El diagnóstico tenía un error de digitación.'],
        ['Servicio N.º 000002', 'En curso, en Diagnóstico'],
        ['Corrección', 'Un evento anterior'],
        ['Cambio de componente', 'Memoria RAM: 8 GB pasó a 16 GB'],
        ['Confirmación', 'El técnico activó el equipo'],
        ['Rechazo', 'Está repetido.'],
        ['Alta', 'Lo registró el cliente'],
      ])
      const iconos = articulos.map((a) => a.querySelector('time + span svg')!.innerHTML)
      expect(new Set(iconos).size).toBe(8)
      // Solo el servicio en curso empieza abierto.
      const botones = articulos.map((a) => a.querySelector('h3 button')!)
      expect(botones.map((b) => b.getAttribute('aria-expanded'))).toEqual(['false', 'false', 'true', 'false', 'false', 'false', 'false', 'false'])
      expect(within(articulos[4]!).queryByText('Ficha actualizada')).toBeNull()
      await usuario.click(botones[4]!)
      expect(within(articulos[4]!).getByText('Ficha actualizada')).toBeTruthy()
    })

    it('solo el servicio en curso despliega sus etapas', async () => {
      apiDeLaFicha()
      await abrirFicha()

      const enCurso = screen.getByRole('list', { name: 'Etapas del servicio N.º 000002' })
      const etapas = within(enCurso).getAllByRole('listitem')
      expect(etapas.map((e) => e.querySelector('h4')?.textContent)).toEqual([
        'Ingreso',
        'Diagnóstico',
      ])
      expect(within(etapas[0]!).getByText('18 de diciembre de 2026, 13:38')).toBeTruthy()
      expect(within(etapas[1]!).getByText('Reemplazar la batería.')).toBeTruthy()
      // Una sola vez: es el título de la etapa, no otra etiqueta debajo.
      expect(within(etapas[1]!).getAllByText('Diagnóstico')).toHaveLength(1)
      // Lo que falta se ve arriba, en el recorrido.
      expect(screen.getByText('Etapa 2 de 4, Diagnóstico.')).toBeTruthy()
      expect(screen.getByText('En curso, en Diagnóstico')).toBeTruthy()

      // El entregado queda plegado.
      expect(screen.queryByRole('list', { name: 'Etapas del servicio N.º 000001' })).toBeNull()
      expect(screen.getByText('Entregado el 2 de diciembre')).toBeTruthy()
    })

    it('un servicio entregado muestra sus etapas y evidencias si se piden', async () => {
      apiDeLaFicha()
      const { usuario } = await abrirFicha()

      const boton = screen.getByRole('button', { name: 'Servicio N.º 000001' })
      expect(boton.getAttribute('aria-expanded')).toBe('false')
      await usuario.click(boton)

      expect(boton.getAttribute('aria-expanded')).toBe('true')
      const etapas = screen.getByRole('list', { name: 'Etapas del servicio N.º 000001' })
      expect(within(etapas).getByText('Se instaló un módulo de RAM.')).toBeTruthy()
      expect(within(etapas).getByText(/Se corrigió después/)).toBeTruthy()
      expect(screen.getByText('Módulo instalado')).toBeTruthy()
      expect(screen.getByText('Resultado de herramienta, 3,0 MB. Subida el', { exact: false })).toBeTruthy()
    })

    it('una corrección dice qué corrige, su motivo y cómo estaba y cómo quedó', async () => {
      apiDeLaFicha()
      const { usuario } = await abrirFicha()
      await usuario.click(screen.getByRole('button', { name: 'Corrección' }))

      const correccion = screen.getByRole('article', { name: 'Corrección' })
      expect(within(correccion).getByText('Diagnóstico del N.º 000001')).toBeTruthy()
      expect(within(correccion).getByText('Diagnóstico del servicio N.º 000001')).toBeTruthy()
      expect(within(correccion).getByText('El diagnóstico tenía un error de digitación.')).toBeTruthy()
      // Solo el campo que cambió; la solución propuesta quedó igual.
      expect(within(correccion).getAllByRole('term').map((t) => t.textContent)).toEqual(['Diagnóstico'])
      // Solo lo que cambió va marcado: "disco." sale y "memoria RAM." entra; "Le falta" queda igual.
      const [antes, ahora] = within(correccion).getAllByRole('definition')
      expect(antes!.textContent).toBe('Antes: Le falta [quitado: disco.]')
      expect(ahora!.textContent).toBe('Ahora: Le falta [agregado: memoria RAM.]')
      expect([...antes!.querySelectorAll('del')].map((d) => d.textContent)).toEqual(['[quitado: disco.]'])
      expect([...ahora!.querySelectorAll('ins')].map((d) => d.textContent)).toEqual(['[agregado: memoria RAM.]'])
    })

    it('solo dice quién registró un evento si no fue el técnico', async () => {
      apiDeLaFicha({
        [`GET /api/equipos/${ID_EQUIPO}/historial`]: () =>
          json(pagina(historialDePrueba.map((e) => (e.tipo === 'alta' ? { ...e, rolAutor: 'cliente' as const } : e)))),
      })
      const { usuario } = await abrirFicha()
      for (const evento of ['Alta', 'Cambio de componente']) await usuario.click(screen.getByRole('button', { name: evento }))
      expect(within(screen.getByRole('article', { name: 'Alta' })).getByText(/Lo registró el cliente\./)).toBeTruthy()
      expect(screen.queryByText(/Lo registró el técnico/)).toBeNull()
    })

    it.each([
      [null, 'Foto agregada'],
      ['foto-anterior', 'Foto cambiada'],
    ])('la foto (antes: %s) no se llama corrección', async (anterior, titulo) => {
      const correccion = {
        objetivo: 'equipo' as const,
        eventoCorregidoId: null,
        motivo: 'Motivo de la foto.',
        versionAnterior: { ficha: { fotoAdjuntoId: anterior } },
        versionNueva: { ficha: { fotoAdjuntoId: 'foto-nueva' } },
        datosPersonales: [],
      }
      apiDeLaFicha({
        [`GET /api/equipos/${ID_EQUIPO}/historial`]: () =>
          json(pagina([{ ...historialDePrueba.find((e) => e.id === 'e4')!, id: 'foto', correccion }, ...historialDePrueba.slice(1)])),
      })
      await abrirFicha()
      const evento = screen.getByRole('article', { name: titulo })
      expect(within(evento).getByText('Motivo de la foto.')).toBeTruthy()
      expect(within(evento).queryByText(/Corrige/)).toBeNull()
      // Un error de verdad se sigue llamando corrección.
      expect(screen.getAllByRole('article', { name: 'Corrección' })).toHaveLength(1)
    })

    it('si hay más de 100 eventos, trae los siguientes al pedirlos', async () => {
      const api = apiDeLaFicha({
        [`GET /api/equipos/${ID_EQUIPO}/historial`]: (peticion) =>
          peticion.parametros.get('pagina') === '2'
            ? // Se registró algo mientras tanto: el último de la primera página vuelve en la segunda.
              json(pagina([historialDePrueba.at(-1)!, { ...historialDePrueba.at(-1)!, id: 'primero', tipo: 'baja', motivo: 'Se reemplazó por uno nuevo.' }], 101, 2))
            : json(pagina(historialDePrueba, 101)),
      })
      const { usuario } = renderizarApp(`/equipos/${equipoDePrueba.codigoQr}`)
      await screen.findByText('101 eventos, del más reciente al más antiguo.')

      await usuario.click(screen.getByRole('button', { name: 'Mostrar más eventos' }))

      expect(await screen.findByText('Se reemplazó por uno nuevo.')).toBeTruthy()
      expect(screen.getAllByRole('article', { name: 'Alta' })).toHaveLength(1)
      expect(api.peticiones.filter((p) => p.ruta.endsWith('/historial')).map((p) => p.parametros.get('orden'))).toEqual(['reciente', 'reciente'])
      expect(api.peticiones.filter((p) => p.ruta.endsWith('/historial')).map((p) => p.parametros.get('pagina'))).toEqual(['1', '2'])
    })
  })

  describe('evidencias', () => {
    it('una imagen se ve con el token y una URL blob: solo cuando se pide', async () => {
      const api = apiDeLaFicha()
      const { usuario } = await abrirFicha()
      await usuario.click(screen.getByRole('button', { name: 'Servicio N.º 000001' }))
      expect(api.peticiones.some((p) => p.ruta.startsWith('/api/evidencias/'))).toBe(false)

      await usuario.click(screen.getByRole('button', { name: 'Ver imagen' }))

      const imagen = await screen.findByRole('img', { name: 'Módulo instalado' })
      expect(imagen.getAttribute('src')).toMatch(/^blob:/)
      expect(conToken(api.peticiones.find((p) => p.ruta === `/api/evidencias/${ID_EVIDENCIA_IMAGEN}/contenido`))).toBe(true)
    })

    it('se descarga con el token y el nombre que pone la API', async () => {
      const descargas = interceptarDescargas()
      const api = apiDeLaFicha()
      const { usuario } = await abrirFicha()
      await usuario.click(screen.getByRole('button', { name: 'Servicio N.º 000001' }))

      const pdf = screen.getByText('Prueba de memoria').closest('li')!
      await usuario.click(within(pdf).getByRole('button', { name: 'Descargar' }))

      await waitFor(() => expect(descargas).toEqual([`evidencia-${ID_EVIDENCIA_PDF}.pdf`]))
      expect(conToken(api.peticiones.find((p) => p.ruta === `/api/evidencias/${ID_EVIDENCIA_PDF}/contenido`))).toBe(true)
    })
  })

  describe('PDF del historial', () => {
    it('se descarga con el token y el nombre que pone la API', async () => {
      const descargas = interceptarDescargas()
      const api = apiDeLaFicha()
      const { usuario } = await abrirFicha()

      await usuario.click(screen.getByRole('button', { name: 'Descargar historial en PDF' }))

      await waitFor(() => expect(descargas).toEqual(['historial-VT-PRUE0001.pdf']))
      const peticion = api.peticiones.find((p) => p.ruta.endsWith('/historial.pdf'))
      expect(conToken(peticion)).toBe(true)
      expect(peticion?.cabeceras.get('Accept')).toBe('*/*')
    })

    it('si el servidor no responde lo dice junto al botón', async () => {
      interceptarDescargas()
      apiDeLaFicha({ [`GET /api/equipos/${ID_EQUIPO}/historial.pdf`]: () => new Response('', { status: 504 }) })
      const { usuario } = await abrirFicha()

      await usuario.click(screen.getByRole('button', { name: 'Descargar historial en PDF' }))

      expect(await screen.findByText(/No se descargó el PDF porque no hubo respuesta del servidor/)).toBeTruthy()
    })
  })

  // La parte interna (notas, precio, minutos) solo la ve el admin y vive en rutas /interno. La API ya la deja fuera de
  // las demás respuestas; estas pruebas aseguran que la ficha no pinta campos que no conoce aunque llegaran, que el
  // cliente nunca pide /interno y que el admin la ve solo en su recuadro.
  describe('campos internos', () => {
    const CENTINELA = 'CENTINELA-INTERNO'
    const interno = { notas: `${CENTINELA} notas`, precio: 987_654_321, minutos: 4_321, notasInternas: CENTINELA, parteInterna: { notas: CENTINELA } }
    const historialConCentinelas = historialDePrueba.map((evento) => ({
      ...evento,
      ...interno,
      servicio: evento.servicio && {
        ...evento.servicio,
        ...interno,
        etapas: evento.servicio.etapas.map((etapa) => ({ ...etapa, ...interno })),
        evidencias: evento.servicio.evidencias.map((evidencia) => ({ ...evidencia, ...interno })),
      },
      cambio: evento.cambio && { ...evento.cambio, ...interno },
    }))

    /** La parte interna real del servicio en curso (e5), como la devuelve /interno. */
    const parteDelServicio = {
      id: 'pi1',
      eventoId: 'e5',
      tipoEvento: 'servicio',
      fechaEvento: '2026-12-10T15:00:00+00:00',
      numeroOrden: 2,
      version: 1,
      notas: 'Nota del técnico',
      precio: 180_000,
      minutosInvertidos: 90,
      motivoCambio: null,
      fecha: '2026-12-10T16:00:00+00:00',
      autorId: usuarioAdmin.id,
      autorNombre: usuarioAdmin.nombre,
    }

    function apiConCentinelas(usuario: Usuario) {
      return apiDeLaFicha({
        'GET /api/auth/me': () => json(usuario),
        [RUTA_EQUIPO]: () => json({ ...equipoDePrueba, ...interno, ficha: { ...equipoDePrueba.ficha, ...interno } }),
        [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina(historialConCentinelas)),
        [`GET /api/equipos/${ID_EQUIPO}/interno`]: () => json(pagina([parteDelServicio])),
      })
    }

    async function abrirTodo() {
      const { usuario } = await abrirFicha()
      for (const evento of ['Servicio N.º 000001', 'Corrección', 'Cambio de componente', 'Alta']) {
        await usuario.click(screen.getByRole('button', { name: evento }))
      }
      await screen.findByRole('img', { name: /Foto del equipo/ })
    }

    const PROHIBIDOS = [CENTINELA, '987654321', '987.654.321', '4321']

    it('el cliente nunca los ve en la ficha ni pide la parte interna', async () => {
      const api = apiConCentinelas(usuarioCliente)
      await abrirTodo()

      const texto = document.body.textContent ?? ''
      for (const prohibido of [...PROHIBIDOS, 'Precio', 'Minutos', 'Notas', 'Parte interna', '180.000']) {
        expect(texto).not.toContain(prohibido)
      }
      expect(api.peticiones.filter((p) => p.ruta.includes('/interno'))).toEqual([])
    })

    it('el admin ve su parte interna solo en el recuadro "Solo la ves tú", y nunca los campos que la ficha no conoce', async () => {
      const api = apiConCentinelas(usuarioAdmin)
      await abrirTodo()

      const recuadro = await screen.findByRole('region', { name: 'Parte interna de Servicio N.º 000002' })
      expect(within(recuadro).getByText('Parte interna. Solo la ves tú.')).toBeTruthy()
      expect(within(recuadro).getByText('$ 180.000')).toBeTruthy()
      expect(within(recuadro).getByText('90 minutos (1 h 30 min)')).toBeTruthy()
      expect(within(recuadro).getByText('Nota del técnico')).toBeTruthy()
      expect(within(recuadro).getByRole('link', { name: 'Editar parte interna' }).getAttribute('href')).toBe(
        '/equipos/VT-PRUE0001/eventos/e5/interno',
      )
      // El servicio entregado no tiene parte interna: ofrece agregarla.
      expect(screen.getByRole('region', { name: 'Parte interna de Servicio N.º 000001' }).textContent).toContain(
        'Agregar parte interna',
      )

      // Fuera de los recuadros no queda nada interno, y los centinelas no aparecen en ningún lado.
      const copia = document.body.cloneNode(true) as HTMLElement
      for (const caja of copia.querySelectorAll('[aria-label^="Parte interna de"]')) caja.remove()
      const fuera = copia.textContent ?? ''
      for (const prohibido of [...PROHIBIDOS, 'Precio', 'Minutos', 'Notas', '180.000', 'Nota del técnico']) {
        expect(fuera).not.toContain(prohibido)
      }
      for (const prohibido of PROHIBIDOS) expect(document.body.textContent).not.toContain(prohibido)
      // Una sola ruta interna: la de todo el equipo, nunca la de un evento suelto.
      expect([...new Set(api.peticiones.filter((p) => p.ruta.includes('/interno')).map((p) => p.ruta))]).toEqual([
        `/api/equipos/${ID_EQUIPO}/interno`,
      ])
    })
  })
})
