// Las dos revisiones de WCAG 2.1 AA que usan las pruebas: la propia y la de axe-core.
import { expect } from '@playwright/test'
import axe from 'axe-core'

/** Corre dentro de la página y devuelve cada problema en una línea. */
export function revisar() {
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

  // Si la API pidió esperar o falló, lo que se ve es el recuadro del sistema y no la página: darla por buena no revisa nada.
  for (const titulo of document.querySelectorAll('h1, h2')) {
    if (visible(titulo) && ['Espera un momento', 'El sistema tuvo un error'].includes(titulo.textContent.trim())) problemas.push(`no es la página: ${di(titulo)}`)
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
export async function revisarConAxe(p) {
  if (!(await p.evaluate(() => 'axe' in window))) await p.evaluate(axe.source)
  return p.evaluate(async () => {
    const { violations } = await window.axe.run(document, { runOnly: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'] })
    return violations.flatMap((regla) => regla.nodes.map((nodo) => `axe ${regla.id}: ${nodo.html.slice(0, 120)}`))
  })
}

export const revisarTodo = async (p) => [...(await p.evaluate(revisar)), ...(await revisarConAxe(p))]

/** Está completo en la pantalla y nada lo tapa: una barra que se queda arriba o abajo lo dejaría "visible" pero debajo. */
export async function seVeEntero(localizador) {
  await expect(localizador).toBeInViewport({ ratio: 1 })
  await expect.poll(() => localizador.evaluate((el) => {
    const { left, top, width, height } = el.getBoundingClientRect()
    const encima = document.elementFromPoint(left + width / 2, top + height / 2)
    return el === encima || el.contains(encima) || encima?.contains(el)
  })).toBe(true)
}

export async function esperarContenido(p) {
  await expect(p.locator('h1').first()).toBeVisible()
  await p.waitForLoadState('networkidle')
}

/** Las dos revisiones en los dos temas, a 375, 768, 1024 y 1440 px, de la página como está. Devuelve cada problema con su tema y su ancho. */
export async function revisarTemasYAnchos(p) {
  const problemas = []
  for (const tema of ['oscuro', 'claro']) {
    await p.evaluate((t) => (document.documentElement.dataset.tema = t), tema)
    for (const ancho of [375, 768, 1024, 1440]) {
      await p.setViewportSize({ width: ancho, height: 800 })
      problemas.push(...(await revisarTodo(p)).map((que) => `(${tema}, ${ancho}): ${que}`))
    }
  }
  return problemas
}
