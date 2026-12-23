// La sesión con mala señal: la API canjea el token de renovación, pero su respuesta no llega y la persona recarga.
import { expect, test } from '@playwright/test'
import { sesionDe } from './personas.js'

test('recargar durante una renovación con la respuesta perdida no cierra la sesión', async ({ browser }) => {
  const { pagina, contexto } = await sesionDe(browser, 'laura')
  const otra = await sesionDe(browser, 'laura')
  const galleta = async () => (await contexto.cookies()).find((c) => c.name === 'vitae_sesion').value
  const antes = await galleta()

  // La primera petición llega a la API y rota el token, pero el navegador se queda esperando. Las demás pasan. No se usa
  // unroute: soltaría la petición retenida, y la página vieja alcanzaría a recibir la cookie nueva antes de recargar.
  let canjeadas = 0
  const enviadas = []
  await pagina.route('**/api/auth/refresh', async (ruta) => {
    if (canjeadas > 0) {
      enviadas.push((await ruta.request().allHeaders()).cookie)
      return ruta.continue()
    }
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

  await pagina.reload()
  await expect(pagina.getByRole('heading', { level: 1, name: 'Equipos' })).toBeVisible()
  // Presentó el token viejo y recibió la misma sesión, no otra.
  expect(enviadas).toEqual([`vitae_sesion=${antes}`])
  expect(await galleta()).toBe(value)

  // Tampoco se cerró su otra sesión.
  await otra.pagina.reload()
  await expect(otra.pagina.getByRole('heading', { level: 1, name: 'Equipos' })).toBeVisible()
})
