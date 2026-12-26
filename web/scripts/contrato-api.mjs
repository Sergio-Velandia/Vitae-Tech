// Escribe los tipos de la API en src/api/contrato.gen.ts a partir de su swagger.json. src/api/contrato.ts compara con
// ellos los tipos que usa la app, así que si la API cambia un nombre, npm run build falla.
//
//   npm run contrato                 lo vuelve a generar (con la API corriendo)
//   npm run contrato:comprobar       falla si el archivo quedó viejo; lo corre la CI
//
// API_DESTINO dice dónde está la API; sin ella, http://localhost:8080.
import fs from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'

const DESTINO = path.resolve(import.meta.dirname, '../src/api/contrato.gen.ts')
const PREFIJO = '#/components/schemas/'

const nombreDe = (ref) => ref.slice(PREFIJO.length)

/** Todas las referencias a esquemas que hay dentro de un valor. */
function referencias(valor, encontradas = new Set()) {
  if (Array.isArray(valor)) for (const v of valor) referencias(v, encontradas)
  else if (valor && typeof valor === 'object') {
    for (const [clave, v] of Object.entries(valor)) {
      if (clave === '$ref' && typeof v === 'string' && v.startsWith(PREFIJO)) encontradas.add(nombreDe(v))
      else referencias(v, encontradas)
    }
  }
  return encontradas
}

/** Los esquemas a los que se llega desde esas partes de cada ruta, con los que usan por dentro. */
function alcanzables(doc, parte) {
  const vistos = new Set()
  const pendientes = Object.values(doc.paths).flatMap((metodos) => Object.values(metodos).flatMap((op) => [...referencias(op[parte])]))
  while (pendientes.length > 0) {
    const nombre = pendientes.pop()
    if (vistos.has(nombre)) continue
    vistos.add(nombre)
    pendientes.push(...referencias(doc.components.schemas[nombre]))
  }
  return vistos
}

function tipoDe(esquema) {
  const base = tipoSinNulo(esquema)
  return esquema.nullable && base !== 'unknown' ? `${base} | null` : base
}

function tipoSinNulo(esquema) {
  if (esquema.$ref) return nombreDe(esquema.$ref)
  if (esquema.allOf) {
    if (esquema.allOf.length !== 1) throw new Error(`allOf con ${esquema.allOf.length} partes: este script solo conoce una`)
    return tipoDe(esquema.allOf[0])
  }
  if (esquema.enum) return esquema.enum.map((v) => `'${v}'`).join(' | ')
  switch (esquema.type) {
    case 'string':
      return 'string'
    case 'integer':
    case 'number':
      return 'number'
    case 'boolean':
      return 'boolean'
    case 'array': {
      const elemento = tipoDe(esquema.items)
      return elemento.includes(' ') ? `(${elemento})[]` : `${elemento}[]`
    }
    case 'object':
      return typeof esquema.additionalProperties === 'object' && Object.keys(esquema.additionalProperties).length > 0
        ? `Record<string, ${tipoDe(esquema.additionalProperties)}>`
        : 'unknown'
    case undefined:
      return 'unknown'
    default:
      throw new Error(`Tipo de esquema desconocido: ${esquema.type}`)
  }
}

export function generar(doc) {
  const respuestas = alcanzables(doc, 'responses')
  const pedidos = alcanzables(doc, 'requestBody')
  const lineas = [
    '// GENERADO por scripts/contrato-api.mjs desde el swagger.json de la API. No se edita a mano: npm run contrato.',
    '',
  ]
  const usados = Object.entries(doc.components.schemas)
    .filter(([nombre]) => respuestas.has(nombre) || pedidos.has(nombre))
    .sort(([a], [b]) => (a < b ? -1 : 1))
  for (const [nombre, esquema] of usados) {
    if (esquema.type !== 'object') {
      lineas.push(`export type ${nombre} = ${tipoDe(esquema)}`, '')
      continue
    }
    // Swagger no dice qué campos exige la API al recibir: en lo que se envía son opcionales. En lo que responde vienen todos.
    const opcional = respuestas.has(nombre) ? '' : '?'
    lineas.push(`export interface ${nombre} {`)
    for (const [campo, tipo] of Object.entries(esquema.properties ?? {})) lineas.push(`  ${campo}${opcional}: ${tipoDe(tipo)}`)
    lineas.push('}', '')
  }
  lineas.push('/** Todo lo que responde la API. contrato.ts debe decir con qué tipo de la app se compara cada uno. */', 'export interface Respuestas {')
  for (const [nombre, esquema] of usados) {
    if (respuestas.has(nombre) && esquema.type === 'object') lineas.push(`  ${nombre}: ${nombre}`)
  }
  lineas.push('}', '')
  return lineas.join('\n')
}

async function principal() {
  const url = `${(process.env.API_DESTINO ?? 'http://localhost:8080').replace(/\/+$/, '')}/swagger/v1/swagger.json`
  const respuesta = await fetch(url).catch(() => null)
  if (!respuesta?.ok) throw new Error(`No se pudo leer ${url}. ¿Está corriendo la API?`)
  const nuevo = generar(await respuesta.json())
  const actual = fs.existsSync(DESTINO) ? fs.readFileSync(DESTINO, 'utf8').replaceAll('\r\n', '\n') : ''
  if (!process.argv.includes('--comprobar')) {
    fs.writeFileSync(DESTINO, nuevo)
    process.stdout.write(actual === nuevo ? 'El contrato ya estaba al día.\n' : 'Contrato generado en src/api/contrato.gen.ts.\n')
    return
  }
  if (actual === nuevo) {
    process.stdout.write('El contrato del frontend coincide con la API.\n')
    return
  }
  const antes = new Set(actual.split('\n'))
  const ahora = new Set(nuevo.split('\n'))
  const diferencias = [
    ...[...antes].filter((l) => !ahora.has(l)).map((l) => `- ${l.trim()}`),
    ...[...ahora].filter((l) => !antes.has(l)).map((l) => `+ ${l.trim()}`),
  ]
  throw new Error(`La API cambió y el contrato del frontend no. Corre "npm run contrato" y arregla lo que no compile:\n${diferencias.join('\n')}`)
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  principal().catch((error) => {
    process.stderr.write(`${error.message}\n`)
    process.exitCode = 1
  })
}
