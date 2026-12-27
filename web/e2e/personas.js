// Las personas ficticias del seed. Sus credenciales se leen de SeedDesarrollo.cs, el único lugar donde están escritas.
import fs from 'node:fs'
import path from 'node:path'
import { expect, test } from '@playwright/test'

const seed = fs.readFileSync(path.resolve(import.meta.dirname, '../../src/VitaeTech.Api/Datos/SeedDesarrollo.cs'), 'utf8')

function constante(nombre) {
  const valor = seed.match(new RegExp(`const string ${nombre} = "([^"]+)"`))?.[1]
  if (!valor) throw new Error(`No está ${nombre} en SeedDesarrollo.cs`)
  return valor
}

const PERSONAS = {
  tecnico: { correo: constante('CorreoAdmin'), contrasena: constante('ContrasenaAdmin'), inicio: 'Panel' },
  laura: { correo: constante('CorreoClienteDosEmpresas'), contrasena: constante('ContrasenaClientes'), inicio: 'Equipos' },
  andres: { correo: constante('CorreoClienteUnaEmpresa'), contrasena: constante('ContrasenaClientes'), inicio: 'Equipos' },
}

/**
 * La API deja iniciar cinco sesiones por minuto con el mismo correo, y entre todos los archivos pueden pasar. Se espera lo que dice la
 * pantalla, una sola vez. La primera vez que entra un cliente, además, la app le pide autorizar el uso de sus datos.
 */
async function terminarDeEntrar(pagina, inicio) {
  const autorizar = pagina.getByRole('button', { name: 'Autorizar y continuar' })
  const titulo = pagina.getByRole('heading', { level: 1, name: inicio })
  const espera = pagina.getByText(/^Demasiados intentos seguidos\. Espera \d+ segundos?/)
  await expect(autorizar.or(titulo).or(espera)).toBeVisible()
  if (await espera.isVisible()) {
    test.info().setTimeout(test.info().timeout + 60_000)
    await pagina.waitForTimeout((Number((await espera.textContent()).match(/\d+/)[0]) + 1) * 1000)
    await pagina.getByRole('button', { name: 'Iniciar sesión' }).click()
    await expect(autorizar.or(titulo)).toBeVisible()
  }
  if (!(await autorizar.isVisible())) return
  await pagina.getByRole('checkbox', { name: /^Leí el aviso/ }).check()
  await autorizar.click()
}

/** Una sesión propia (su contexto de navegador) con lo que esa persona le pidió a la API. */
export async function sesionDe(navegador, quien, opciones = {}) {
  const { correo, contrasena, inicio } = PERSONAS[quien]
  const contexto = await navegador.newContext({ viewport: { width: 390, height: 844 }, ...opciones })
  const pagina = await contexto.newPage()
  const pedidas = []
  pagina.on('request', (p) => pedidas.push(`${p.method()} ${new URL(p.url()).pathname}`))
  await pagina.goto('/entrar')
  await pagina.getByLabel('Correo').fill(correo)
  await pagina.getByLabel('Contraseña', { exact: true }).fill(contrasena)
  await pagina.getByRole('button', { name: 'Iniciar sesión' }).click()
  await terminarDeEntrar(pagina, inicio)
  await expect(pagina.getByRole('heading', { level: 1, name: inicio })).toBeVisible()
  return { pagina, contexto, pedidas }
}
