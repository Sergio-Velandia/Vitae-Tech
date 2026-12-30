// Reglas de diseño de CLAUDE.md que se pueden revisar en el código. Si una se rompe, esta prueba dice dónde.
import { describe, expect, it } from 'vitest'
import estilos from './estilos.css?raw'

const fuentes = import.meta.glob<string>(['./**/*.{ts,tsx}', '!./**/*.test.{ts,tsx}', '!./pruebas/**'], {
  query: '?raw',
  import: 'default',
  eager: true,
})

const archivos = Object.entries(fuentes)

function buscar(patron: RegExp, filtro: (ruta: string) => boolean = () => true) {
  return archivos
    .filter(([ruta]) => filtro(ruta))
    .flatMap(([ruta, texto]) =>
      texto.split('\n').flatMap((linea, i) => (patron.test(linea) ? [`${ruta}:${i + 1}: ${linea.trim()}`] : [])),
    )
}

describe('reglas de diseño', () => {
  it('revisa todos los componentes', () => {
    expect(archivos.length).toBeGreaterThan(10)
  })

  it('los componentes usan tokens, nunca colores sueltos', () => {
    expect(buscar(/#(?:[0-9a-f]{8}|[0-9a-f]{6}|[0-9a-f]{3})\b/i)).toEqual([])
    expect(buscar(/\b(?:bg|text|border|ring|outline|fill|stroke|decoration)-\[(?:#|rgb|hsl|oklch|color)/)).toEqual([])
  })

  it('la voz del sistema (capa C: recuadro azul y VT323) solo vive en src/arranque, salvo el nombre de la marca', () => {
    const fueraDeArranque = (ruta: string) => !ruta.startsWith('./arranque/')
    expect(buscar(/\b(?:bg-bios|text-bios|border-bios|outline-bios)/, fueraDeArranque)).toEqual([])
    // La letra tiene una sola excepción: el nombre de la marca, en el encabezado y en los dos pies (el delgado y el completo).
    expect(buscar(/\bfont-arranque\b/, fueraDeArranque).map((donde) => donde.split(':')[0])).toEqual(['./componentes/NombreMarca.tsx'])
    expect([...new Set(buscar(/<NombreMarca\b/).map((donde) => donde.split(':')[0]))].sort()).toEqual(['./componentes/Marcos.tsx', './componentes/Pie.tsx'])
  })

  it('la placa plateada (capa A) solo va en las tarjetas de equipos y en la marca del encabezado', () => {
    expect(buscar(/className=.*\bplaca\b/).map((donde) => donde.split(':')[0])).toEqual(['./componentes/Placa.tsx'])
    expect(buscar(/<Placa\b/).map((donde) => donde.split(':')[0]).sort()).toEqual([
      './componentes/Marcos.tsx',
      './componentes/TarjetaEquipo.tsx',
      './paginas/Panel.tsx',
    ])
    expect(estilos).not.toMatch(/\.placa:(?:hover|focus|active)/)
  })

  it('toda fecha se pide con CampoFecha: el del navegador cambia de idioma y de orden según el equipo', () => {
    expect(buscar(/type="(?:date|datetime-local|month|week)"/).map((donde) => donde.split(':')[0])).toEqual(['./componentes/CampoFecha.tsx'])
  })

  it('las tarjetas salen de TARJETA: el mismo fondo y el mismo borde en toda la aplicación', () => {
    expect(buscar(/\bborder border-borde\/\d+ bg-panel/)).toEqual([expect.stringContaining('./componentes/tarjeta.ts')])
  })

  it('el rojo del consecutivo es solo del papel: la aplicación no lo tiene', () => {
    expect(estilos.toLowerCase()).not.toContain('b3261e')
    expect(estilos).not.toMatch(/rojo/i)
  })

  // 3:1 contra la tarjeta es lo que pide la AA para lo que no es texto.
  it.each(['oscuro', 'claro'])('los colores de la fuerza de la contraseña se distinguen de la tarjeta en el tema %s', (tema) => {
    const valor = (token: string) => estilos.match(new RegExp(`--${token}: (#[0-9a-f]{6});`))![1]!
    const luz = (hex: string) => {
      const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255).map((v) => (v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4))
      return 0.2126 * r! + 0.7152 * g! + 0.0722 * b!
    }
    const panel = luz(valor(`${tema}-panel`))
    const colores = [1, 2, 3].map((n) => valor(`${tema}-fuerza-${n}`))
    expect(new Set(colores).size).toBe(3)
    for (const color of colores) {
      const [claro, oscuro] = [luz(color), panel].sort((x, y) => y - x)
      expect((claro! + 0.05) / (oscuro! + 0.05)).toBeGreaterThanOrEqual(3)
    }
  })

  it('nada se anima con transition: all', () => {
    expect(estilos).not.toMatch(/transition:\s*all/)
    expect(buscar(/\btransition-all\b/)).toEqual([])
  })

  it('cada animación del CSS tiene su versión con movimiento reducido', () => {
    const animadas = [...estilos.matchAll(/^\.([\w-]+)\s*\{[^}]*animation:/gm)].map((m) => m[1])
    const reducido = /@media \(prefers-reduced-motion: reduce\)\s*\{([\s\S]*?)\n\}/.exec(estilos)?.[1] ?? ''
    expect(animadas.length).toBeGreaterThan(0)
    for (const clase of animadas) expect(reducido).toContain(`.${clase}`)
  })
})
