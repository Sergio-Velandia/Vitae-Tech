import { describe, expect, it } from 'vitest'
import { cuantoLleva, dia, enSegundos, fecha, fechaHora, nombreCampo, numeroOrden, tamanoArchivo, valorCampo } from './formato.ts'

describe('formatos (iguales a los del PDF)', () => {
  it('las fechas van en hora de Colombia (UTC−5), sin importar la zona del celular', () => {
    expect(fechaHora('2026-11-20T18:38:31.08+00:00')).toBe('20 de noviembre de 2026, 13:38')
    // A las 3 de la mañana en UTC todavía es el día anterior en Colombia.
    expect(fecha('2026-01-01T03:00:00Z')).toBe('31 de diciembre de 2025')
    expect(dia('2025-03-15')).toBe('15 de marzo de 2025')
  })

  it('los días que lleva un servicio son días del calendario en Colombia, no periodos de 24 horas', () => {
    const ahora = Date.parse('2026-12-21T14:00:00Z')
    expect(cuantoLleva('2026-12-21T13:00:00Z', ahora)).toBe('Ingresó hoy')
    // Las 23:00 del día anterior en Colombia: diez horas antes, pero ya es otro día.
    expect(cuantoLleva('2026-12-21T04:00:00Z', ahora)).toBe('Lleva 1 día')
    expect(cuantoLleva('2026-12-19T20:00:00Z', ahora)).toBe('Lleva 2 días')
    // El reloj del celular atrasado no da días negativos.
    expect(cuantoLleva('2026-12-23T20:00:00Z', ahora)).toBe('Ingresó hoy')
  })

  it('un segundo va en singular', () => {
    expect(enSegundos(1)).toBe('1 segundo')
    expect(enSegundos(37)).toBe('37 segundos')
  })

  it('el número de la orden lleva seis cifras', () => {
    expect(numeroOrden(1)).toBe('000001')
    expect(numeroOrden(128)).toBe('000128')
  })

  it('nombres y valores de los campos de una corrección', () => {
    expect(nombreCampo('ram_gb')).toBe('RAM')
    expect(nombreCampo('ramGb')).toBe('RAM')
    expect(nombreCampo('asignado_a')).toBe('Asignado a')
    expect(valorCampo('ramGb', 16)).toBe('16 GB')
    expect(valorCampo('almacenamientoTipo', 'nvme')).toBe('NVMe')
    expect(valorCampo('tipo', 'todo_en_uno')).toBe('Todo en uno')
    expect(valorCampo('licenciasAlDia', false)).toBe('No')
    expect(valorCampo('serial', null)).toBe('(vacío)')
    expect(valorCampo('fotoAdjuntoId', 'abc')).toBe('con foto')
    expect(valorCampo('fechaCompra', '2025-03-15')).toBe('15 de marzo de 2025')
  })

  it('tamaños de archivo', () => {
    expect(tamanoArchivo(512)).toBe('512 B')
    expect(tamanoArchivo(204_800)).toBe('200 KB')
    expect(tamanoArchivo(3_145_728)).toBe('3,0 MB')
  })
})
