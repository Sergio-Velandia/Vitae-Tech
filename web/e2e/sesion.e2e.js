// La sesión con mala señal: la API canjea el token de renovación, pero su respuesta no llega y la persona recarga.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'

test('recargar durante una renovación con la respuesta perdida no cierra la sesión', async ({ browser }) => {
  const { pagina, contexto } = await sesionDe(browser, 'laura')
  const otra = await sesionDe(browser, 'laura')
  const galleta = async () => (await contexto.cookies()).find((c) => c.name === 'vitae_sesion').value
  const antes = await galleta()

  // La petición llega a la API y rota el token, pero el navegador se queda esperando.
  let canjeadas = 0
  await pagina.route('**/api/auth/refresh', async (ruta) => {
    const respuesta = await contexto.request.fetch(ruta.request(), { headers: { cookie: `vitae_sesion=${antes}` } })
    expect(respuesta.status()).toBe(200)
    canjeadas++
  })
  await pagina.reload({ waitUntil: 'commit' })
  await expect.poll(() => canjeadas).toBe(1)
  // El navegador nunca recibió la cookie nueva: sigue con la vieja.
  const { name, value, ...resto } = (await contexto.cookies()).find((c) => c.name === 'vitae_sesion')
  expect(value).not.toBe(antes)
  await contexto.addCookies([{ name, ...resto, value: antes }])

  await pagina.unroute('**/api/auth/refresh')
  await pagina.reload()
  await expect(pagina.getByRole('heading', { level: 1, name: 'Equipos' })).toBeVisible()
  expect(await galleta()).toBe(value)

  // Tampoco se cerró su otra sesión.
  await otra.pagina.reload()
  await expect(otra.pagina.getByRole('heading', { level: 1, name: 'Equipos' })).toBeVisible()
})
