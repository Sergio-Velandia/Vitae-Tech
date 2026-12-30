import { act, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { hoyEnColombia, partesDelDia } from '../utilidades/fechas.ts'
import { CampoFecha } from './CampoFecha.tsx'

type Props = Partial<Parameters<typeof CampoFecha>[0]>
let cambiarPorFuera: (valor: string) => void

function montar(props: Props = {}) {
  const alSalir = vi.fn<() => void>()
  let ultimo = props.valor ?? ''
  function Prueba() {
    const [valor, setValor] = useState(props.valor ?? '')
    ultimo = valor
    cambiarPorFuera = setValor
    return (
      <>
        <CampoFecha id="compra" etiqueta="Fecha de compra" {...props} valor={valor} alCambiar={setValor} alSalir={alSalir} />
        <button type="button">Otra cosa</button>
      </>
    )
  }
  render(<Prueba />)
  return { usuario: userEvent.setup(), alSalir, valor: () => ultimo, campo: () => screen.getByLabelText<HTMLInputElement>(/^Fecha de compra/) }
}

const abrir = async (usuario: ReturnType<typeof userEvent.setup>) => {
  await usuario.click(screen.getByRole('button', { name: 'Abrir calendario: Fecha de compra' }))
  return within(screen.getByRole('dialog', { name: 'Calendario: Fecha de compra' }))
}
const conFoco = () => document.activeElement?.getAttribute('aria-label')

describe('campo de fecha', () => {
  it('se escribe a mano: entrega la fecha para la API y al salir la deja como dd/mm/aaaa', async () => {
    const { usuario, valor, campo, alSalir } = montar()
    await usuario.type(campo(), '5/3/2026')
    expect(valor()).toBe('2026-03-05')
    // Sin reescribir lo que la persona escribe mientras lo hace.
    expect(campo().value).toBe('5/3/2026')
    await usuario.tab()
    // El botón del calendario es parte del campo.
    expect(alSalir).not.toHaveBeenCalled()
    await usuario.tab()
    expect(alSalir).toHaveBeenCalledOnce()
    expect(campo().value).toBe('05/03/2026')
  })

  it('lo que no es una fecha no se borra ni se calla: llega tal cual a la validación', async () => {
    const { usuario, valor, campo } = montar()
    await usuario.type(campo(), '31/04/2026')
    await usuario.click(screen.getByRole('button', { name: 'Otra cosa' }))
    expect([valor(), campo().value]).toEqual(['31/04/2026', '31/04/2026'])
  })

  it('si el valor cambia por fuera, lo muestra', () => {
    const { campo } = montar({ valor: '2026-03-05' })
    act(() => cambiarPorFuera('2025-12-24'))
    expect(campo().value).toBe('24/12/2025')
  })

  it('el calendario está en español, con la semana desde el lunes, y abre en la fecha escrita', async () => {
    const { usuario, valor, campo } = montar({ valor: '2026-03-05' })
    const calendario = await abrir(usuario)

    expect(calendario.getByRole('grid', { name: 'marzo de 2026' })).toBeTruthy()
    expect(calendario.getAllByRole('columnheader').map((c) => c.querySelector('.sr-only')!.textContent)).toEqual([
      'lunes', 'martes', 'miércoles', 'jueves', 'viernes', 'sábado', 'domingo',
    ])
    expect(conFoco()).toBe('jueves, 5 de marzo de 2026')
    expect([...document.querySelectorAll('td[aria-selected="true"]')].map((d) => d.textContent)).toEqual(['5'])

    await usuario.click(calendario.getByRole('button', { name: 'viernes, 20 de marzo de 2026' }))
    expect([valor(), campo().value]).toEqual(['2026-03-20', '20/03/2026'])
    expect(screen.queryByRole('dialog')).toBeNull()
    expect(conFoco()).toBe('Abrir calendario: Fecha de compra')
  })

  it('se cambia de año y de mes de una vez, sin pasar mes por mes', async () => {
    const { usuario, valor } = montar({ valor: '2026-03-31' })
    const calendario = await abrir(usuario)
    await usuario.selectOptions(calendario.getByRole('combobox', { name: 'Año' }), '2019')
    await usuario.selectOptions(calendario.getByRole('combobox', { name: 'Mes' }), 'febrero')
    // El foco sigue en la lista: quien usa el teclado no pierde el lugar.
    expect(conFoco()).toBe('Mes')
    await usuario.click(calendario.getByRole('button', { name: 'jueves, 28 de febrero de 2019' }))
    expect(valor()).toBe('2019-02-28')
  })

  it('con el teclado: flechas, Inicio, Fin, página y Mayús, y Enter elige', async () => {
    const { usuario, valor } = montar({ valor: '2026-03-05' })
    await abrir(usuario)
    const pasos: [string, string][] = [
      ['{ArrowRight}', 'viernes, 6 de marzo de 2026'],
      ['{ArrowDown}', 'viernes, 13 de marzo de 2026'],
      ['{Home}', 'lunes, 9 de marzo de 2026'],
      ['{End}', 'domingo, 15 de marzo de 2026'],
      ['{ArrowUp}{ArrowUp}{ArrowLeft}', 'sábado, 28 de febrero de 2026'],
      ['{PageDown}', 'sábado, 28 de marzo de 2026'],
      ['{Shift>}{PageUp}{/Shift}', 'viernes, 28 de marzo de 2025'],
      ['{PageUp}', 'viernes, 28 de febrero de 2025'],
    ]
    for (const [teclas, dia] of pasos) {
      await usuario.keyboard(teclas)
      expect(conFoco()).toBe(dia)
    }
    // Un solo día recibe el foco con Tab.
    expect(screen.getAllByRole('button').filter((b) => b.closest('td') && b.tabIndex === 0)).toHaveLength(1)
    await usuario.keyboard('{Enter}')
    expect(valor()).toBe('2025-02-28')
  })

  it('no deja pasar del límite, ni con el ratón ni con el teclado', async () => {
    const { usuario } = montar({ valor: '2026-03-05', max: '2026-03-10' })
    const calendario = await abrir(usuario)
    expect(calendario.getByRole<HTMLButtonElement>('button', { name: 'miércoles, 11 de marzo de 2026' }).disabled).toBe(true)
    expect(calendario.getByRole('button', { name: 'Mes siguiente' }).getAttribute('aria-disabled')).toBe('true')
    await usuario.click(calendario.getByRole('button', { name: 'Mes siguiente' }))
    expect(calendario.getByRole('grid', { name: 'marzo de 2026' })).toBeTruthy()
    expect(calendario.getByRole<HTMLOptionElement>('option', { name: 'abril' }).disabled).toBe(true)
    calendario.getByRole('button', { name: 'jueves, 5 de marzo de 2026' }).focus()
    await usuario.keyboard('{PageDown}')
    expect(conFoco()).toBe('martes, 10 de marzo de 2026')
  })

  it('ofrece hoy, y borrar solo si puede quedar vacío; Alt y flecha abajo lo abre desde el campo', async () => {
    const { usuario, valor, campo } = montar({ valor: '2026-03-05', opcional: true })
    const calendario = await abrir(usuario)
    await usuario.click(calendario.getByRole('button', { name: 'Borrar' }))
    expect([valor(), campo().value]).toEqual(['', ''])

    await usuario.click(campo())
    await usuario.keyboard('{Alt>}{ArrowDown}{/Alt}')
    const otra = within(screen.getByRole('dialog'))
    expect(otra.queryByRole('button', { name: 'Borrar' })).toBeNull()
    expect(otra.getByRole('grid').getAttribute('aria-label')).toContain(String(partesDelDia(hoyEnColombia()).anio))
    await usuario.click(otra.getByRole('button', { name: 'Hoy' }))
    expect(valor()).toBe(hoyEnColombia())
  })

  it('en una pantalla táctil es el campo de fecha del teléfono', () => {
    vi.stubGlobal('matchMedia', (consulta: string) => ({ matches: consulta === '(pointer: coarse)' }))
    const { campo } = montar({ valor: '2026-03-05', max: '2026-12-29' })
    expect([campo().type, campo().value, campo().max]).toEqual(['date', '2026-03-05', '2026-12-29'])
    expect(screen.queryByRole('button', { name: /^Abrir calendario/ })).toBeNull()
  })
})
