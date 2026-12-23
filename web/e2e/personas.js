// Las personas ficticias del seed. Sus credenciales se leen de SeedDesarrollo.cs, el único lugar donde están escritas.
import fs from 'node:fs'
import path from 'node:path'
import { expect } from '@playwright/test'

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
  await expect(pagina.getByRole('heading', { level: 1, name: inicio })).toBeVisible()
  return { pagina, contexto, pedidas }
}
