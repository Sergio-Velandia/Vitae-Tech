import { describe, expect, it } from 'vitest'
import { diaCompleto, enElMes, entre, errorDeFecha, escribirFecha, leerFecha, semanasDelMes, separarHora, sumarDias, sumarMeses } from './fechas.ts'

describe('fechas', () => {
  it.each([
    ['15/03/2026', '2026-03-15'],
    ['5/3/2026', '2026-03-05'],
    ['05-03-2026', '2026-03-05'],
    [' 5.3.2026 ', '2026-03-05'],
    ['05032026', '2026-03-05'],
    ['29/02/2028', '2028-02-29'],
  ])('lee "%s" con el día primero', (escrito, iso) => {
    expect(leerFecha(escrito)).toBe(iso)
    expect(errorDeFecha(iso)).toBeUndefined()
  })

  it.each(['', '15/03', '15/03/26', '29/02/2027', '31/04/2026', '15/13/2026', '00/01/2026', '01/01/0026', '2026-03-15', 'ayer'])('no toma "%s" por una fecha', (escrito) => {
    expect(leerFecha(escrito)).toBeNull()
  })

  it('distingue lo mal escrito de lo que no existe, y vacío no es un error', () => {
    expect(errorDeFecha('')).toBeUndefined()
    expect(errorDeFecha('15/03')).toMatch(/^Escribe la fecha como día\/mes\/año/)
    expect(errorDeFecha('31/04/2026')).toMatch(/^Esa fecha no existe/)
    expect(errorDeFecha('2026-04-31')).toBeDefined()
  })

  it('la muestra como dd/mm/aaaa y deja como está lo que todavía no es una fecha', () => {
    expect([escribirFecha('2026-03-05'), escribirFecha('5/3'), escribirFecha('')]).toEqual(['05/03/2026', '5/3', ''])
  })

  it('la semana empieza el lunes', () => {
    // El 1 de marzo de 2026 es domingo: va solo en la primera semana, en la última columna.
    const marzo = semanasDelMes(2026, 2)
    expect(marzo[0]).toEqual([null, null, null, null, null, null, '2026-03-01'])
    expect(marzo[1]![0]).toBe('2026-03-02')
    expect(marzo.flat().filter(Boolean)).toHaveLength(31)
    expect(diaCompleto('2026-03-02')).toBe('lunes, 2 de marzo de 2026')
  })

  it('al cambiar de mes o de año se queda en un día que existe', () => {
    expect(sumarMeses('2026-01-31', 1)).toBe('2026-02-28')
    expect(sumarMeses('2028-02-29', -12)).toBe('2027-02-28')
    expect(sumarMeses('2026-01-15', -1)).toBe('2025-12-15')
    expect(enElMes('2026-03-31', 2025, 3)).toBe('2025-04-30')
    expect(sumarDias('2026-12-31', 1)).toBe('2027-01-01')
    expect([entre('2027-01-01', undefined, '2026-12-29'), entre('2020-01-01', '2021-01-01', undefined)]).toEqual(['2026-12-29', '2021-01-01'])
  })

  it('separa la hora aunque el día esté a medio escribir', () => {
    expect([separarHora('2026-11-30T15:00'), separarHora('30/1T'), separarHora('')]).toEqual([['2026-11-30', '15:00'], ['30/1', ''], ['', '']])
  })
})
