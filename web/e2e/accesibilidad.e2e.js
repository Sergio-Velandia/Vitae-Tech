// WCAG 2.1 AA de lo que se puede medir en un navegador, en los dos temas, a 375, 768, 1024 y 1440 px. Son dos revisiones que se
// complementan: las reglas A y AA de axe-core, y la propia, que mide lo que axe no: recorrido con teclado, foco visible,
// áreas táctiles de 44 px, borde de los campos, desborde y movimiento reducido.
import fs from 'node:fs'
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'
import { esperarContenido, revisar, revisarConAxe, revisarTemasYAnchos, revisarTodo, seVeEntero } from './revision.js'

const FICHA = '/equipos/VT-TREB0001'
const PAGINAS = {
  tecnico: [
    '/panel', '/equipos', '/equipos?buscar=no-existe', '/revision', '/equipos/nuevo', FICHA, `${FICHA}/corregir`, `${FICHA}/servicio/etapa`,
    `${FICHA}/foto`, `${FICHA}/baja`, '/equipos/VT-TREB0002/trasladar', '/equipos/VT-TREB0003', '/equipos/VT-TREB0003/confirmar/ajustar', '/equipos/VT-TREB0003/rechazar',
    '/administracion/empresas', '/administracion/empresas/nueva', '/administracion/usuarios', '/administracion/usuarios/nuevo', '/administracion/borrados', '/administracion/borrados/nueva',
  ],
  laura: ['/equipos', '/equipos/nuevo', FICHA, '/equipos/VT-TREB0003', '/equipos/VT-NOEXISTE', '/administracion'],
  // Un registro rechazado, con su aviso.
  andres: ['/equipos/VT-ROJA0002'],
}

/** Tab hasta volver al principio: todo recibe el foco, en orden, y se ve dónde está. */
async function recorrerConTeclado(p) {
  const problemas = []
  // Desde el principio de la página, no desde el título que recibió el foco al llegar.
  await p.evaluate(() => {
    document.body.tabIndex = -1
    document.body.focus()
    document.body.removeAttribute('tabindex')
  })
  const vistos = []
  for (let i = 0; i < 200; i++) {
    await p.keyboard.press('Tab')
    const actual = await p.evaluate(() => {
      // Una barra que se queda arriba o abajo no puede tapar lo enfocado.
      const tapadoPorUnaBarra = (elemento, { left, top, width, height }) => {
        const encima = document.elementFromPoint(left + width / 2, top + height / 2)
        const barra = encima?.closest('.botones-a-la-vista, .accion-a-la-vista, .sticky')
        return Boolean(barra) && !barra.contains(elemento)
      }
      const el = document.activeElement
      if (!el || el === document.body) return null
      window.visitadosConTab ??= new WeakSet()
      // Un campo de hora tiene varias paradas por dentro: hora, minutos y reloj.
      if (window.ultimoConTab === el && el.type === 'time') return 'sigue'
      window.ultimoConTab = el
      if (window.visitadosConTab.has(el)) return null
      window.visitadosConTab.add(el)
      const e = getComputedStyle(el)
      const caja = el.getBoundingClientRect()
      return {
        que: `<${el.tagName.toLowerCase()}> "${(el.textContent || el.id).trim().slice(0, 40)}"`,
        seVe: e.outlineStyle !== 'none' && parseFloat(e.outlineWidth) >= 2,
        enPantalla: caja.bottom > 0 && caja.top < window.innerHeight,
        tapado: tapadoPorUnaBarra(el, caja),
      }
    })
    if (!actual) break
    if (actual === 'sigue') continue
    vistos.push(actual.que)
    if (!actual.seVe) problemas.push(`foco que no se ve: ${actual.que}`)
    if (actual.tapado) problemas.push(`foco tapado: ${actual.que}`)
    if (!actual.enPantalla) problemas.push(`foco fuera de la pantalla: ${actual.que}`)
  }
  const esperados = await p.evaluate(() =>
    [...document.querySelectorAll('a[href], button:not(:disabled), input:not(:disabled), select:not(:disabled), textarea:not(:disabled)')].filter(
      (el) => el.checkVisibility() && el.type !== 'radio',
    ).length)
  if (vistos.length < esperados) problemas.push(`el teclado llegó a ${vistos.length} controles de ${esperados}`)
  // Las pantallas del sistema no tienen menú que saltar.
  if ((await p.locator('header').count()) > 0 && !vistos[0]?.includes('Saltar al contenido')) problemas.push(`lo primero no es "Saltar al contenido", es ${vistos[0]}`)
  return problemas
}

async function revisarPaginas(p, rutas) {
  const problemas = []
  for (const ruta of rutas) {
    await p.goto(ruta)
    await esperarContenido(p)
    // La línea de vida con todos los eventos abiertos: cerrados, su contenido no se revisaría.
    const cerrados = p.locator('article button[aria-expanded="false"]')
    while ((await cerrados.count()) > 0) await cerrados.first().click()
    await p.waitForLoadState('networkidle')
    problemas.push(...(await revisarTemasYAnchos(p)).map((que) => `${ruta} ${que}`))
    problemas.push(...(await recorrerConTeclado(p)).map((que) => `${ruta} (teclado): ${que}`))
  }
  return problemas
}

for (const quien of Object.keys(PAGINAS)) {
  test(`las páginas de ${quien} cumplen AA`, async ({ browser }) => {
    test.setTimeout(240_000)
    const { pagina } = await sesionDe(browser, quien)
    expect(await revisarPaginas(pagina, PAGINAS[quien])).toEqual([])

    // Aquí y no en una prueba aparte: la API deja iniciar cinco sesiones por minuto con el mismo correo.
    if (quien === 'tecnico') {
      await revisarBotonesALaVista(pagina)
      await revisarPanelEnElCelular(pagina)
    }
    if (!PAGINAS[quien].includes(FICHA)) return
    await pagina.goto(FICHA)
    await expect(pagina.getByText('Etapa 2 de 4, Diagnóstico.')).toBeAttached()
    // Los días que lleva el servicio son para el técnico; el cliente lee qué significa la etapa.
    await expect(pagina.getByText(/Lleva \d+ día|Ingresó hoy/)).toHaveCount(quien === 'tecnico' ? 1 : 0)
    await expect(pagina.getByText('El técnico ya encontró la falla. Falta repararla.')).toHaveCount(quien === 'tecnico' ? 0 : 1)
  })
}

/** En computador, el botón de cada formulario se ve sin bajar. El que repasa lo que se va a guardar, no: antes se lee. */
async function revisarBotonesALaVista(p) {
  await p.setViewportSize({ width: 1440, height: 720 })
  const enviar = p.locator('main form button[type=submit]').first()
  for (const ruta of [
    '/equipos/nuevo', `${FICHA}/servicio/etapa`, '/equipos/VT-TREB0002/trasladar', '/equipos/VT-TREB0003/confirmar/ajustar',
    '/administracion/empresas/nueva', '/administracion/usuarios/nuevo', '/administracion/borrados/nueva', `${FICHA}/corregir`,
  ]) {
    await p.goto(ruta)
    await esperarContenido(p)
    await seVeEntero(enviar)
  }
  await p.getByLabel('Marca').fill('Marca corregida')
  for (const paso of ['Ficha técnica', 'Más datos', 'Revisa la corrección']) {
    await enviar.click()
    await expect(p.locator('form h2')).toHaveText(paso)
    // Los botones no responden justo después de cambiar de paso.
    await p.waitForTimeout(600)
    if (paso !== 'Revisa la corrección') await seVeEntero(enviar)
  }
}

/** En el celular, el panel dice en qué lista se está y sus botones ocupan todo el ancho. */
async function revisarPanelEnElCelular(pagina) {
  await pagina.goto('/panel')
  await esperarContenido(pagina)
  // El encabezado: dos filas en el celular y una sola desde 640 px.
  for (const [ancho, alto] of [[320, 96], [375, 96], [640, 56], [768, 56], [1024, 56]]) {
    await pagina.setViewportSize({ width: ancho, height: 667 })
    expect((await pagina.getByRole('banner').boundingBox()).height, `a ${ancho} px`).toBe(alto)
  }
  await pagina.setViewportSize({ width: 375, height: 667 })

  // La lupa, en la fila del campo y con su nombre.
  const campo = await pagina.getByLabel('Buscar equipo').boundingBox()
  const lupa = await pagina.getByRole('button', { name: 'Buscar', exact: true }).boundingBox()
  expect([lupa.y, lupa.height]).toEqual([campo.y, campo.height])

  const lista = pagina.getByRole('region', { name: /^Servicios en curso/ })
  const tarjeta = lista.getByRole('listitem').first()
  const boton = tarjeta.getByRole('link', { name: /^Registrar/ })
  const [ancho, disponible] = [(await boton.boundingBox()).width, (await tarjeta.boundingBox()).width]
  // Lo que falta son los 16 px de margen y el borde de la tarjeta a cada lado.
  expect(disponible - ancho).toBeLessThanOrEqual(34)

  // Con el botón al final de la pantalla, el título de la lista sigue a la vista.
  await boton.evaluate((el) => window.scrollTo(0, el.getBoundingClientRect().bottom + window.scrollY - 200))
  await expect(lista.getByRole('heading', { level: 2 })).toBeInViewport({ ratio: 1 })
}

test('iniciar sesión, la invitación, la privacidad y la página que no existe cumplen AA', async ({ page }) => {
  expect(await revisarPaginas(page, ['/entrar', '/invitacion', '/privacidad', '/privacidad?version=1', '/no-existe'])).toEqual([])
})

test('con la API caída, el recuadro del sistema cumple AA y tiene su letra', async ({ page }) => {
  await page.route('**/api/**', (r) => r.abort())
  await page.goto('/equipos')
  await expect(page.getByRole('heading', { name: 'Sin conexión con el servidor' })).toBeVisible()
  await page.evaluate(() => document.fonts.ready)
  expect(await page.evaluate(() => document.fonts.check('24px VT323'))).toBe(true)
  expect(await revisarTodo(page)).toEqual([])
})

test('en las páginas públicas el pie es el completo, está al final con la versión del proyecto, y la marca lleva la VT323', async ({ page }) => {
  const { version } = JSON.parse(fs.readFileSync(new URL('../package.json', import.meta.url), 'utf8'))
  await page.setViewportSize({ width: 375, height: 1200 })
  await page.goto('/entrar')
  await esperarContenido(page)
  const pie = page.getByRole('contentinfo')
  await expect(pie.getByRole('link')).toHaveText(['Iniciar sesión', 'Equipos', 'Privacidad', 'Borrar mis datos'])
  await expect(pie.getByText(`v${version}`, { exact: true })).toBeVisible()
  const caja = await pie.boundingBox()
  expect(caja.y + caja.height).toBe(1200)
  for (const marca of [pie, page.getByRole('banner')]) {
    const nombre = marca.getByText(/^Vitae Tech/).last()
    await expect(nombre).toHaveCSS('font-family', /VT323/)
    // A 25 px los píxeles de la letra caen en píxeles de la pantalla.
    await expect(nombre).toHaveCSS('font-size', '25px')
    expect((await nombre.boundingBox()).x % 1).toBe(0)
  }
})

test('en el tema oscuro el pie es un gris apagado con texto claro; en el claro, el gris del banner con texto azul', async ({ page }) => {
  await page.goto('/entrar')
  await esperarContenido(page)
  const pie = page.getByRole('contentinfo')
  for (const [tema, fondo, texto] of [['oscuro', 'rgb(42, 46, 51)', 'rgb(192, 192, 192)'], ['claro', 'rgb(192, 192, 192)', 'rgb(0, 24, 168)']]) {
    await page.evaluate((t) => (document.documentElement.dataset.tema = t), tema)
    await expect(pie).toHaveCSS('background-color', fondo)
    await expect(pie.getByText(/^Vitae Tech/).last()).toHaveCSS('color', texto)
    expect(await page.evaluate(revisar)).toEqual([])
  }
})

test('axe-core encuentra un error si lo hay', async ({ page }) => {
  await page.goto('/entrar')
  await esperarContenido(page)
  await page.evaluate(() => document.querySelector('main').insertAdjacentHTML('beforeend', '<button type="button"></button>'))
  expect(await revisarConAxe(page)).toEqual([expect.stringContaining('axe button-name')])
})

test('la revisión no da por buena la pantalla de una API que pide esperar o que falla', async ({ page }) => {
  for (const [status, titulo] of [[429, 'Espera un momento'], [500, 'El sistema tuvo un error']]) {
    await page.route('**/api/**', (r) => r.fulfill({ status, contentType: 'application/problem+json', headers: { 'Retry-After': '9' }, body: '{}' }))
    await page.goto('/equipos')
    await expect(page.getByRole('heading', { name: titulo })).toBeVisible()
    expect(await page.evaluate(revisar)).toContainEqual(expect.stringContaining(`no es la página: <h1> "${titulo}`))
    await page.unroute('**/api/**')
  }
})

test('con movimiento reducido nada se mueve; sin él, solo el cursor de la carga', async ({ browser }) => {
  for (const [reducedMotion, animaciones] of [['reduce', 0], ['no-preference', 1]]) {
    const pagina = await (await browser.newContext({ reducedMotion })).newPage()
    await pagina.route('**/api/**', () => {}) // Nunca responde: queda la pantalla de carga.
    await pagina.goto('/')
    await expect(pagina.getByRole('heading', { name: 'Cargando' })).toBeVisible()
    expect(await pagina.evaluate(() => document.getAnimations().length)).toBe(animaciones)
  }
})

test('al enviar un formulario con errores, el foco va al primero y el lector sabe cuál es', async ({ page }) => {
  await page.goto('/entrar')
  await page.getByRole('button', { name: 'Iniciar sesión' }).press('Enter')
  const correo = page.getByLabel('Correo')
  await expect(correo).toBeFocused()
  await expect(correo).toHaveAttribute('aria-invalid', 'true')
  await expect(correo).toHaveAccessibleDescription('Escribe tu correo.')
})
