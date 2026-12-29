import { render } from '@testing-library/react'
import { expect, it } from 'vitest'
import { BarraDeFuerza } from './BarraDeFuerza.tsx'

it('cada nivel tiene su color y su texto: el color nunca es la única señal', () => {
  const niveles = ['tranquilo1234', 'pato azul 21', 'zapato rojo canta', 'correcto caballo batería grapa'].map((contrasena) => {
    const { container, unmount } = render(<BarraDeFuerza contrasena={contrasena} />)
    const llenos = [...container.querySelectorAll('[aria-hidden] span')].filter((t) => /\bbg-/.test(t.className))
    const nivel = { llenos: llenos.length, color: new Set(llenos.map((t) => t.className.match(/\bbg-\S+/)![0])), texto: container.querySelector('p')!.textContent }
    unmount()
    return nivel
  })
  expect(niveles.map((n) => n.llenos)).toEqual([1, 2, 3, 4])
  expect(niveles.map((n) => n.color.size)).toEqual([1, 1, 1, 1])
  expect(new Set(niveles.flatMap((n) => [...n.color])).size).toBe(4)
  expect(new Set(niveles.map((n) => n.texto)).size).toBe(4)
})
