import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { BotonTema } from './BotonTema.tsx'

describe('tema', () => {
  it('el oscuro es el de siempre; el botón cambia al claro y lo recuerda', async () => {
    const usuario = userEvent.setup()
    render(<BotonTema />)

    await usuario.click(screen.getByRole('button', { name: 'Cambiar a tema claro' }))

    expect(document.documentElement.dataset.tema).toBe('claro')
    expect(localStorage.getItem('vitae-tema')).toBe('claro')
    expect(screen.getByRole('button', { name: 'Cambiar a tema oscuro' })).toBeTruthy()
  })

  it('al volver a abrir la página respeta el tema elegido', () => {
    localStorage.setItem('vitae-tema', 'claro')
    render(<BotonTema />)
    expect(screen.getByRole('button', { name: 'Cambiar a tema oscuro' })).toBeTruthy()
  })
})
