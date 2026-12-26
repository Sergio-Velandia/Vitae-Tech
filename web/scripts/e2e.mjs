// npm run e2e: las pruebas de punta a punta con su propia API y su propia base, en el puerto 8090 (docker-compose.e2e.yml).
// Registran equipos y servicios, que en Vitae Tech no se borran: por eso nunca usan la base de desarrollo.
//
//   npm run e2e                          todas
//   npm run e2e -- pantalla-vieja        solo un archivo
//   API_DESTINO=http://… npm run e2e     contra una API ya levantada, que queda con lo que registren las pruebas
import { spawnSync } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import path from 'node:path'

const web = path.resolve(import.meta.dirname, '..')
const propia = !process.env.API_DESTINO
const entorno = {
  ...process.env,
  API_DESTINO: process.env.API_DESTINO ?? 'http://localhost:8090',
  E2E_JWT_CLAVE: randomBytes(48).toString('base64'),
}

const correr = (programa, argumentos) => spawnSync(programa, argumentos, { cwd: web, env: entorno, stdio: 'inherit' }).status ?? 1
const compose = (...argumentos) => correr('docker', ['compose', '-f', path.resolve(web, '../docker-compose.e2e.yml'), ...argumentos])

async function esperarApi() {
  for (let intento = 0; intento < 90; intento++) {
    const lista = await fetch(`${entorno.API_DESTINO}/swagger/v1/swagger.json`).then((r) => r.ok, () => false)
    if (lista) return
    await new Promise((seguir) => setTimeout(seguir, 1000))
  }
  if (propia) compose('logs', '--tail', '40', 'api')
  throw new Error(`La API no respondió en ${entorno.API_DESTINO}.`)
}

let salida = 1
try {
  if (propia && compose('up', '--build', '-d', '--quiet-pull') !== 0) throw new Error('No se pudo levantar la API de las pruebas.')
  await esperarApi()
  salida = correr(process.execPath, [path.join(web, 'node_modules/@playwright/test/cli.js'), 'test', ...process.argv.slice(2)])
  if (propia && salida !== 0) compose('logs', '--tail', '40', 'api')
} finally {
  if (propia) compose('down', '--volumes')
}
process.exit(salida)
