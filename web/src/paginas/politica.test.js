// Lee del disco los textos de la API: el índice y los resúmenes de la app tienen que corresponder a la edición que se publica.
import fs from 'node:fs'
import { describe, expect, it } from 'vitest'
import { lineaDeLectura, partirPolitica, seccionALaVista } from './politica.ts'

const privacidad = '../src/VitaeTech.Api/Privacidad'
const politica = fs.readFileSync(`${privacidad}/Textos/politica.md`, 'utf8').replaceAll('\r\n', '\n')

describe('la política', () => {
  it('se parte en sus secciones sin perder texto, y todas tienen un nombre corto', () => {
    const { notas, introduccion, secciones } = partirPolitica(politica)
    expect(notas).toEqual(['Borrador, pendiente de revisión por una persona calificada.'])
    expect(introduccion).toMatch(/^Esta política explica/)
    expect(secciones.map((s) => s.titulo)).toEqual(politica.match(/^## .*/gm).map((t) => t.slice(3)))
    const partes = [...notas.map((n) => `> ${n}`), introduccion, ...secciones.map((s) => `## ${s.titulo}\n\n${s.texto}`)]
    expect(partes.join('\n\n')).toBe(politica.trim())
    expect(secciones.map((s) => s.corto).filter((corto) => corto.length > 20)).toEqual([])
  })

  // Los resúmenes de Consentimiento.tsx y Privacidad.tsx dicen en corto lo que dicen el aviso y la política. Con una edición nueva,
  // se leen los dos, se corrigen si hace falta y se cambia este número.
  it('los resúmenes de la app se revisaron con la edición que se publica', () => {
    const ediciones = [...fs.readFileSync(`${privacidad}/EdicionesPrivacidad.cs`, 'utf8').matchAll(/^\s+new\((\d+), PideAceptar/gm)]
    expect(Number(ediciones.at(-1)[1])).toBe(2)
  })
})

describe('la sección que se marca en el índice', () => {
  const secciones = (...arribas) => arribas.map((arriba, i) => ({ id: `s${i + 1}`, arriba }))
  it.each([
    ['al comienzo, la primera', secciones(500, 900, 1300), Infinity, 's1'],
    ['la que ya llegó a la parte alta de la pantalla', secciones(-400, 300, 700), 2000, 's2'],
    ['todavía no, si va por la mitad', secciones(-400, 450, 900), 2000, 's1'],
    ['en la última pantalla, las que no alcanzan a subir', secciones(-400, 450, 700), 400, 's2'],
    ['al final, la última', secciones(-400, 100, 780), 0, 's3'],
    ['sin secciones, ninguna', [], 2000, undefined],
  ])('%s', (_, lista, restante, esperada) => {
    expect(seccionALaVista(lista, lineaDeLectura(800, restante))).toBe(esperada)
  })
})
