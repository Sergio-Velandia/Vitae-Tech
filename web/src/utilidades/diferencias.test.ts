import { describe, expect, it } from 'vitest'
import { comparar, palabras } from './diferencias.ts'

const marcado = (tramos: { tipo: string; texto: string }[]) =>
  tramos.map((t) => (t.tipo === 'igual' ? t.texto : t.tipo === 'quitado' ? `[-${t.texto}-]` : `{+${t.texto}+}`)).join('')

describe('comparar palabra por palabra', () => {
  it('parte el texto en palabras con sus espacios', () => {
    expect(palabras('Se cambió  la batería.')).toEqual(['Se ', 'cambió  ', 'la ', 'batería.'])
    expect(palabras('')).toEqual([])
  })

  it('marca solo lo que salió y lo que entró', () => {
    const resultado = comparar('Le falta disco.', 'Le falta memoria RAM.')!
    expect(marcado(resultado.antes)).toBe('Le falta [-disco.-]')
    expect(marcado(resultado.ahora)).toBe('Le falta {+memoria RAM.+}')
  })

  it('encuentra cambios en medio y conserva lo igual a los dos lados', () => {
    const resultado = comparar(
      'La batería conserva el 41 % de su capacidad original.',
      'La batería conserva el 14 % de su capacidad.',
    )!
    expect(marcado(resultado.antes)).toBe('La batería conserva el [-41 -]% de su [-capacidad original.-]')
    expect(marcado(resultado.ahora)).toBe('La batería conserva el {+14 +}% de su {+capacidad.+}')
  })

  it('no marca nada si los textos son iguales, si uno está vacío o si cambió casi todo', () => {
    expect(comparar('igual', 'igual')).toBeNull()
    expect(comparar('', 'Algo nuevo')).toBeNull()
    expect(comparar('Uno dos tres cuatro cinco', 'Seis siete ocho nueve uno')).toBeNull()
  })

  it('un cambio de espacios no cuenta como palabra cambiada', () => {
    const resultado = comparar('8 GB  DDR4', '16 GB DDR4')!
    expect(marcado(resultado.ahora)).toBe('{+16 +}GB DDR4')
  })

  it('no compara textos enormes: muestra los dos completos', () => {
    const largo = Array.from({ length: 1200 }, (_, i) => `palabra${i}`).join(' ')
    expect(comparar(largo, `${largo} más`)).toBeNull()
  })
})
