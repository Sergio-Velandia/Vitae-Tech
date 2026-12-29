import { screen } from '@testing-library/react'
import { expect, it, vi } from 'vitest'
import { conSesion, json, usuarioAdmin } from './pruebas/apiSimulada.ts'
import { renderizarApp } from './pruebas/renderizar.tsx'

// Como si una publicación nueva hubiera quitado el archivo que esta pestaña todavía espera.
vi.mock('./paginas/administracion/modulo.ts', () => {
  throw new Error('404')
})

it('si una parte de la app no se puede descargar, ofrece recargar y el borrador sigue ahí', async () => {
  conSesion({ 'GET /api/auth/me': () => json(usuarioAdmin) })
  const { usuario } = renderizarApp('/equipos')
  sessionStorage.setItem('vitae-borrador:alguien:algo', '{"motivo":"a medias"}')

  await usuario.click(await screen.findByRole('link', { name: 'Administración' }))

  expect(await screen.findByRole('heading', { level: 1, name: 'No se pudo abrir esta página' })).toBeTruthy()
  expect(screen.getByRole('button', { name: 'Recargar la página' })).toBeTruthy()
  expect(screen.getByText(/lo que escribiste sigue ahí/)).toBeTruthy()
  expect(sessionStorage).toHaveLength(1)
})
