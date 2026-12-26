// WCAG 2.1 AA de lo que se puede medir en un navegador, en los dos temas, a 375 y 1280 px. Son dos revisiones que se
// complementan: las reglas A y AA de axe-core, y la propia, que mide lo que axe no: recorrido con teclado, foco visible,
// áreas táctiles de 44 px, borde de los campos, desborde y movimiento reducido.
import fs from 'node:fs'
import { expect, test } from '@playwright/test'
import axe from 'axe-core'
import { sesionDe } from './personas.js'

const FICHA = '/equipos/VT-TREB0001'
const PAGINAS = {
  tecnico: [
    '/panel', '/equipos', '/equipos?buscar=no-existe', '/revision', '/equipos/nuevo', FICHA, `${FICHA}/corregir`, `${FICHA}/servicio/etapa`,
    `${FICHA}/foto`, `${FICHA}/baja`, '/equipos/VT-TREB0003', '/equipos/VT-TREB0003/confirmar/ajustar', '/equipos/VT-TREB0003/rechazar',
    '/administracion/empresas', '/administracion/empresas/nueva', '/administracion/usuarios', '/administracion/usuarios/nuevo',
  ],
  laura: ['/equipos', '/equipos/nuevo', FICHA, '/equipos/VT-TREB0003', '/equipos/VT-NOEXISTE', '/administracion'],
  // Un registro rechazado, con su aviso.
  andres: ['/equipos/VT-ROJA0002'],
}

/** Corre dentro de la página y devuelve cada problema en una línea. */
function revisar() {
  const problemas = []
  const visible = (el) => el.checkVisibility({ visibilityProperty: true, opacityProperty: true }) && el.getClientRects().length > 0
  const soloLector = (el) => el.closest('.sr-only') !== null
  const di = (el) => `<${el.tagName.toLowerCase()}> "${(el.textContent || el.getAttribute('aria-label') || el.id).trim().slice(0, 40)}"`

  // Contraste del texto contra el primer fondo opaco de sus ancestros.
  const lienzo = document.createElement('canvas').getContext('2d', { willReadFrequently: true })
  const rgba = (color) => {
    lienzo.clearRect(0, 0, 1, 1)
    lienzo.fillStyle = color
    lienzo.fillRect(0, 0, 1, 1)
    return [...lienzo.getImageData(0, 0, 1, 1).data]
  }
  const luz = ([r, g, b]) => {
    const [x, y, z] = [r, g, b].map((v) => (v / 255 <= 0.04045 ? v / 255 / 12.92 : ((v / 255 + 0.055) / 1.055) ** 2.4))
    return 0.2126 * x + 0.7152 * y + 0.0722 * z
  }
  const fondoDe = (el) => {
    for (let e = el; e; e = e.parentElement) {
      const color = rgba(getComputedStyle(e).backgroundColor)
      if (color[3] === 255) return color
    }
    return [255, 255, 255, 255]
  }
  const contraste = (a, b) => {
    const [claro, oscuro] = [luz(a), luz(b)].sort((x, y) => y - x)
    return (claro + 0.05) / (oscuro + 0.05)
  }
  const textos = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT)
  let medidos = 0
  while (textos.nextNode()) {
    const el = textos.currentNode.parentElement
    if (!textos.currentNode.textContent.trim() || !visible(el) || soloLector(el) || el.closest('script, style, noscript, :disabled')) continue
    const estilo = getComputedStyle(el)
    const grande = parseFloat(estilo.fontSize) >= 24 || (parseFloat(estilo.fontSize) >= 18.66 && Number(estilo.fontWeight) >= 700)
    const valor = contraste(rgba(estilo.color), fondoDe(el))
    medidos++
    if (valor < (grande ? 3 : 4.5)) problemas.push(`contraste ${valor.toFixed(2)}: ${di(el)}`)
  }
  if (medidos === 0) problemas.push('no hay texto que medir')

  // Controles: nombre, borde de los campos y área táctil (los enlaces dentro de una frase no cuentan).
  for (const el of document.querySelectorAll('a[href], button, input, select, textarea')) {
    if (!visible(el) || soloLector(el)) continue
    const deCampo = el.matches('input, select, textarea')
    const nombre = deCampo
      ? [...(el.labels ?? [])].map((l) => l.textContent).join('') || el.getAttribute('aria-label')
      : el.getAttribute('aria-label') || el.textContent || el.querySelector('img')?.alt
    if (!nombre?.trim()) problemas.push(`sin nombre: ${di(el)}`)
    if (deCampo && !['radio', 'checkbox', 'file'].includes(el.type)) {
      const borde = contraste(rgba(getComputedStyle(el).borderTopColor), fondoDe(el.parentElement))
      if (borde < 3) problemas.push(`borde del campo ${borde.toFixed(2)}: ${di(el)}`)
    }
    const area = (deCampo && ['radio', 'checkbox'].includes(el.type) ? (el.closest('label') ?? el.labels?.[0] ?? el) : el).getBoundingClientRect()
    const enFrase = el.matches('a') && getComputedStyle(el).display === 'inline'
    if (!enFrase && (area.height < 43.5 || area.width < 43.5) && !el.closest('a[href="#contenido"]')) {
      problemas.push(`área táctil de ${Math.round(area.width)} × ${Math.round(area.height)}: ${di(el)}`)
    }
  }

  // Estructura: un h1, sin saltos de nivel, una región principal, ids únicos y referencias que existen.
  const titulos = [...document.querySelectorAll('h1, h2, h3, h4, h5, h6')].filter(visible)
  const niveles = titulos.map((t) => Number(t.tagName[1]))
  if (niveles.filter((n) => n === 1).length !== 1) problemas.push(`${niveles.filter((n) => n === 1).length} títulos h1`)
  niveles.forEach((n, i) => i > 0 && n > niveles[i - 1] + 1 && problemas.push(`salta de h${niveles[i - 1]} a h${n}: ${di(titulos[i])}`))
  if (document.querySelectorAll('main').length !== 1) problemas.push('no hay una sola región principal')
  const ids = [...document.querySelectorAll('[id]')].map((e) => e.id)
  for (const repetido of new Set(ids.filter((id, i) => ids.indexOf(id) !== i))) problemas.push(`id repetido: ${repetido}`)
  for (const atributo of ['aria-labelledby', 'aria-describedby', 'aria-controls']) {
    for (const el of document.querySelectorAll(`[${atributo}]`)) {
      for (const id of el.getAttribute(atributo).split(/\s+/)) if (!document.getElementById(id)) problemas.push(`${atributo} sin destino: ${id}`)
    }
  }
  // El recorrido de un servicio: sus cuatro palabras caben y no se tocan.
  for (const recorrido of [...document.querySelectorAll('[data-recorrido]')].filter(visible)) {
    const palabras = [...recorrido.querySelectorAll('span')].map((p) => p.getBoundingClientRect())
    const separaciones = palabras.map((p, i) => (palabras[i + 1]?.left ?? recorrido.getBoundingClientRect().right) - p.right)
    if (separaciones.length !== 4 || Math.min(...separaciones) < 4) problemas.push(`recorrido apretado: ${separaciones.map(Math.round)}`)
  }
  for (const img of document.querySelectorAll('img:not([alt])')) problemas.push(`imagen sin alt: ${img.src}`)
  if (document.documentElement.lang !== 'es') problemas.push('sin idioma')
  if (document.documentElement.scrollWidth > window.innerWidth) problemas.push('se desborda a lo ancho')
  return problemas
}

/** Las reglas A y AA de axe-core. Se inyecta en cada carga de la página. */
async function revisarConAxe(p) {
  if (!(await p.evaluate(() => 'axe' in window))) await p.evaluate(axe.source)
  return p.evaluate(async () => {
    const { violations } = await window.axe.run(document, { runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'] })
    return violations.flatMap((regla) => regla.nodes.map((nodo) => `axe ${regla.id}: ${nodo.html.slice(0, 120)}`))
  })
}

const revisarTodo = async (p) => [...(await p.evaluate(revisar)), ...(await revisarConAxe(p))]

async function esperarContenido(p) {
  await expect(p.locator('h1').first()).toBeVisible()
  await p.waitForLoadState('networkidle')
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
      const el = document.activeElement
      if (!el || el === document.body) return null
      window.visitadosConTab ??= new WeakSet()
      if (window.visitadosConTab.has(el)) return null
      window.visitadosConTab.add(el)
      const e = getComputedStyle(el)
      const caja = el.getBoundingClientRect()
      return {
        que: `<${el.tagName.toLowerCase()}> "${(el.textContent || el.id).trim().slice(0, 40)}"`,
        seVe: e.outlineStyle !== 'none' && parseFloat(e.outlineWidth) >= 2,
        enPantalla: caja.bottom > 0 && caja.top < window.innerHeight,
      }
    })
    if (!actual) break
    vistos.push(actual.que)
    if (!actual.seVe) problemas.push(`foco que no se ve: ${actual.que}`)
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
    for (const tema of ['oscuro', 'claro']) {
      await p.evaluate((t) => (document.documentElement.dataset.tema = t), tema)
      for (const ancho of [375, 1280]) {
        await p.setViewportSize({ width: ancho, height: 800 })
        problemas.push(...(await revisarTodo(p)).map((que) => `${ruta} (${tema}, ${ancho}): ${que}`))
      }
    }
    problemas.push(...(await recorrerConTeclado(p)).map((que) => `${ruta} (teclado): ${que}`))
  }
  return problemas
}

for (const quien of Object.keys(PAGINAS)) {
  test(`las páginas de ${quien} cumplen AA`, async ({ browser }) => {
    const { pagina } = await sesionDe(browser, quien)
    expect(await revisarPaginas(pagina, PAGINAS[quien])).toEqual([])

    // Aquí y no en una prueba aparte: la API deja iniciar cinco sesiones por minuto con el mismo correo.
    if (!PAGINAS[quien].includes(FICHA)) return
    await pagina.goto(FICHA)
    await expect(pagina.getByText('Etapa 2 de 4, Diagnóstico.')).toBeAttached()
    // Los días que lleva el servicio son para el técnico; el cliente lee qué significa la etapa.
    await expect(pagina.getByText(/Lleva \d+ día|Ingresó hoy/)).toHaveCount(quien === 'tecnico' ? 1 : 0)
    await expect(pagina.getByText('El técnico ya encontró la falla. Falta repararla.')).toHaveCount(quien === 'tecnico' ? 0 : 1)
  })
}

test('en el celular, el panel dice en qué lista se está y sus botones ocupan todo el ancho', async ({ browser }) => {
  const { pagina } = await sesionDe(browser, 'tecnico', { viewport: { width: 375, height: 667 } })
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
})

test('iniciar sesión, la invitación y la página que no existe cumplen AA', async ({ page }) => {
  expect(await revisarPaginas(page, ['/entrar', '/invitacion', '/no-existe'])).toEqual([])
})

test('con la API caída, el recuadro del sistema cumple AA y tiene su letra', async ({ page }) => {
  await page.route('**/api/**', (r) => r.abort())
  await page.goto('/equipos')
  await expect(page.getByRole('heading', { name: 'Sin conexión con el servidor' })).toBeVisible()
  await page.evaluate(() => document.fonts.ready)
  expect(await page.evaluate(() => document.fonts.check('24px VT323'))).toBe(true)
  expect(await revisarTodo(page)).toEqual([])
})

test('el pie está al final de la página, con la versión del proyecto, y la marca lleva la VT323', async ({ page }) => {
  const { version } = JSON.parse(fs.readFileSync(new URL('../package.json', import.meta.url), 'utf8'))
  await page.setViewportSize({ width: 375, height: 1200 })
  await page.goto('/entrar')
  await esperarContenido(page)
  const pie = page.getByRole('contentinfo')
  await expect(pie).toHaveText(`Vitae Tech v${version}`)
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
