// npm run demo: la demo pública en este computador, en http://localhost:5180, con su propia API y su propio PostgreSQL
// (docker-compose.demo.yml). No usa la base de desarrollo ni puede llegar a ella. Se detiene con Ctrl + C, que además la borra.
//
//   npm run demo            se reinicia cada 2 horas, como la pública
//   npm run demo -- 3       cada 3 minutos, para ver el reinicio (de 2 a 1440)
//   npm run demo -- parar   la borra si quedó arriba (por ejemplo, si se cerró la terminal)
import { spawn, spawnSync } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import path from 'node:path'

const API = 'http://localhost:8095'
const web = path.resolve(import.meta.dirname, '..')
const [argumento] = process.argv.slice(2)
const parar = argumento === 'parar'
const minutos = parar ? 120 : Number(argumento ?? 120)
if (!Number.isInteger(minutos) || minutos < 2 || minutos > 1440) {
  process.stderr.write('Los minutos entre reinicios van de 2 a 1440. Ejemplo: npm run demo -- 3' + '\n')
  process.exit(1)
}

// Claves de un solo uso: duran lo que dure esta demo y no se guardan.
const entorno = {
  ...process.env,
  API_DESTINO: API,
  DEMO_MINUTOS: String(minutos),
  DEMO_JWT_CLAVE: randomBytes(48).toString('base64'),
  DEMO_POSTGRES_PASSWORD: randomBytes(24).toString('hex'),
}

const correr = (programa, argumentos) => spawnSync(programa, argumentos, { cwd: web, env: entorno, stdio: 'inherit' }).status ?? 1
const compose = (...argumentos) => correr('docker', ['compose', '-f', path.resolve(web, '../docker-compose.demo.yml'), ...argumentos])
const vite = (...argumentos) => [path.join(web, 'node_modules/vite/bin/vite.js'), ...argumentos, '--mode', 'demo', '--outDir', 'node_modules/.demo']

async function esperarApi() {
  for (let intento = 0; intento < 90; intento++) {
    if (await fetch(`${API}/api/demo`).then((r) => r.ok, () => false)) return
    await new Promise((seguir) => setTimeout(seguir, 1000))
  }
  compose('logs', '--tail', '40', 'api')
  throw new Error(`La API de la demo no respondió en ${API}.`)
}

if (parar) process.exit(compose('down', '--volumes'))

let salida = 1
try {
  // Siempre desde cero: la contraseña de la base es nueva en cada arranque.
  compose('down', '--volumes')
  if (compose('up', '--build', '-d', '--quiet-pull') !== 0) throw new Error('No se pudo levantar la demo.')
  await esperarApi()
  if (correr(process.execPath, vite('build', '--emptyOutDir')) !== 0) throw new Error('No se pudo compilar la app de la demo.')

  process.stdout.write(`\nDemo lista en http://localhost:5180. Se reinicia cada ${minutos} minutos. Ctrl + C la detiene y la borra.\n\n`)
  const servidor = spawn(process.execPath, vite('preview', '--port', '5180'), { cwd: web, env: entorno, stdio: 'inherit' })
  // Ctrl + C llega también al servidor: aquí solo se espera a que cierre, para borrar los contenedores después.
  process.on('SIGINT', () => {})
  process.on('SIGTERM', () => servidor.kill())
  await new Promise((cerrado) => servidor.on('close', cerrado))
  salida = 0
} catch (error) {
  process.stderr.write(error.message + '\n')
} finally {
  compose('down', '--volumes')
}
process.exit(salida)
