import { render, screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { Campo, CampoContrasena } from './Campo.tsx'
import { AreaTexto, CampoArchivo, Opciones, Seleccion } from './Controles.tsx'

const comunes = { id: 'dato', etiqueta: 'Dato', pista: 'La ayuda.', error: 'El error.', valor: '', alCambiar: () => undefined }

it.each([
  ['Campo', () => <Campo {...comunes} />],
  ['CampoContrasena', () => <CampoContrasena {...comunes} />],
  ['AreaTexto', () => <AreaTexto {...comunes} />],
  ['Seleccion', () => <Seleccion {...comunes} opciones={[]} />],
  ['Opciones', () => <Opciones {...comunes} opciones={[{ valor: 'a', texto: 'A' }]} />],
  ['CampoArchivo', () => <CampoArchivo {...comunes} acepta="image/png" archivo={null} />],
])('en %s la ayuda va debajo de la caja, ligada al campo junto con el error', (_, control) => {
  render(control())
  const pista = screen.getByText('La ayuda.')
  const campo = document.getElementById('dato')!
  expect(campo.getAttribute('aria-describedby')).toBe('dato-pista dato-error')
  expect(pista.id).toBe('dato-pista')
  const caja = campo.querySelector('input') ?? campo
  expect(caja.compareDocumentPosition(pista) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
})
