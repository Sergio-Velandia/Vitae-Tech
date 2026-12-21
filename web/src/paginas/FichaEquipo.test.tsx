import { screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { Usuario } from '../api/tipos.ts'
import { archivo, conSesion, json, usuarioCliente, type PeticionSimulada } from '../pruebas/apiSimulada.ts'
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
  await screen.findByText('5 eventos, del más antiguo al más reciente.')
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
      expect(titulos).toEqual(['Alta', 'Servicio N.º 000001', 'Cambio de componente', 'Corrección', 'Servicio N.º 000002'])
      expect(within(linea).getByText('20 de noviembre de 2026, 13:38')).toBeTruthy()
    })

    it('solo el servicio en curso despliega sus etapas', async () => {
      apiDeLaFicha()
      await abrirFicha()

      const enCurso = screen.getByRole('list', { name: 'Etapas del servicio N.º 000002' })
      const etapas = within(enCurso).getAllByRole('listitem')
      expect(etapas.map((e) => e.querySelector('h4')?.firstChild?.textContent)).toEqual([
        'Ingreso',
        'Diagnóstico',
        'Tratamiento',
        'Entrega',
      ])
      expect(etapas[1]?.getAttribute('aria-current')).toBe('step')
      expect(within(etapas[2]!).getByText('Pendiente.')).toBeTruthy()
      expect(screen.getByText('En curso, en la etapa Diagnóstico.')).toBeTruthy()

      // El entregado queda plegado.
      expect(screen.queryByRole('list', { name: 'Etapas del servicio N.º 000001' })).toBeNull()
      expect(screen.getByText('Entregado el 2 de diciembre de 2026, 13:38.')).toBeTruthy()
    })

    it('un servicio entregado muestra sus etapas y evidencias si se piden', async () => {
      apiDeLaFicha()
      const { usuario } = await abrirFicha()

      const boton = screen.getByRole('button', { name: 'Ver etapas y evidencias' })
      expect(boton.getAttribute('aria-expanded')).toBe('false')
      await usuario.click(boton)

      expect(boton.getAttribute('aria-expanded')).toBe('true')
      expect(boton.textContent).toBe('Ocultar etapas y evidencias')
      const etapas = screen.getByRole('list', { name: 'Etapas del servicio N.º 000001' })
      expect(within(etapas).getByText('Se instaló un módulo de RAM.')).toBeTruthy()
      expect(within(etapas).getByText(/Se corrigió después/)).toBeTruthy()
      expect(screen.getByText('Módulo instalado')).toBeTruthy()
      expect(screen.getByText('Resultado de herramienta, 3,0 MB. Subida el', { exact: false })).toBeTruthy()
    })

    it('una corrección dice qué corrige, su motivo y cómo estaba y cómo quedó', async () => {
      apiDeLaFicha()
      await abrirFicha()

      const correccion = screen.getByRole('article', { name: 'Corrección' })
      expect(within(correccion).getByText('Corrige el servicio N.º 000001, etapa Diagnóstico.')).toBeTruthy()
      expect(within(correccion).getByText('El diagnóstico tenía un error de digitación.')).toBeTruthy()
      // Solo el campo que cambió; la solución propuesta quedó igual.
      expect(within(correccion).getAllByRole('term').map((t) => t.textContent)).toEqual(['Diagnóstico'])
      expect(within(correccion).getByText('Le falta disco.')).toBeTruthy()
      expect(within(correccion).getByText('Le falta memoria RAM.')).toBeTruthy()
    })

    it('si hay más de 100 eventos, trae los siguientes al pedirlos', async () => {
      const api = apiDeLaFicha({
        [`GET /api/equipos/${ID_EQUIPO}/historial`]: (peticion) =>
          peticion.parametros.get('pagina') === '2'
            ? json(pagina([{ ...historialDePrueba[0]!, id: 'ultimo', tipo: 'baja', motivo: 'Se reemplazó por uno nuevo.' }], 101, 2))
            : json(pagina(historialDePrueba, 101)),
      })
      const { usuario } = renderizarApp(`/equipos/${equipoDePrueba.codigoQr}`)
      await screen.findByText('101 eventos, del más antiguo al más reciente.')

      await usuario.click(screen.getByRole('button', { name: 'Mostrar más eventos' }))

      expect(await screen.findByText('Se reemplazó por uno nuevo.')).toBeTruthy()
      expect(api.peticiones.filter((p) => p.ruta.endsWith('/historial')).map((p) => p.parametros.get('pagina'))).toEqual(['1', '2'])
    })
  })

  describe('evidencias', () => {
    it('una imagen se ve con el token y una URL blob: solo cuando se pide', async () => {
      const api = apiDeLaFicha()
      const { usuario } = await abrirFicha()
      await usuario.click(screen.getByRole('button', { name: 'Ver etapas y evidencias' }))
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
      await usuario.click(screen.getByRole('button', { name: 'Ver etapas y evidencias' }))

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
  // estas respuestas; esta prueba asegura que la ficha tampoco la pide ni pinta campos que no conoce, aunque llegaran.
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

    it.each<[string, Usuario]>([
      ['el cliente', usuarioCliente],
      ['el admin (su parte interna llega en el bloque 5, en otra vista)', { ...usuarioCliente, rol: 'admin' }],
    ])('%s nunca los ve en la ficha ni se piden', async (_, usuario) => {
      const api = apiDeLaFicha({
        'GET /api/auth/me': () => json(usuario),
        [RUTA_EQUIPO]: () => json({ ...equipoDePrueba, ...interno, ficha: { ...equipoDePrueba.ficha, ...interno } }),
        [`GET /api/equipos/${ID_EQUIPO}/historial`]: () => json(pagina(historialConCentinelas)),
      })
      const { usuario: persona } = await abrirFicha()
      await persona.click(screen.getByRole('button', { name: 'Ver etapas y evidencias' }))
      await screen.findByRole('img', { name: /Foto del equipo/ })

      const texto = document.body.textContent ?? ''
      for (const prohibido of [CENTINELA, '987654321', '987.654.321', '4321', 'Precio', 'Minutos', 'Notas']) {
        expect(texto).not.toContain(prohibido)
      }
      expect(api.peticiones.filter((p) => p.ruta.includes('/interno'))).toEqual([])
    })
  })
})
