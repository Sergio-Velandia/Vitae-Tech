// Los ejemplos que se ven sin entrar (el buscador, la etiqueta del inicio de sesión) nunca son de un equipo que exista.
import fs from 'node:fs'
import { describe, expect, it } from 'vitest'

const deLaApp = fs
  .readdirSync('src', { recursive: true })
  .map((ruta) => `src/${ruta.replaceAll('\\', '/')}`)
  .filter((ruta) => /\.tsx?$/.test(ruta) && !ruta.includes('.test.') && !ruta.startsWith('src/pruebas/'))
const visibles = [...deLaApp, 'public/etiqueta-ejemplo.svg', 'index.html']
const codigos = visibles.flatMap((ruta) => [...fs.readFileSync(ruta, 'utf8').matchAll(/VT-([A-Z0-9]{8})\b/g)].map((m) => `${ruta} ${m[1]}`))

describe('los códigos de ejemplo', () => {
  it('no son de los equipos de prueba de la base', () => {
    const seed = fs.readFileSync('../src/VitaeTech.Api/Datos/SeedDesarrollo.cs', 'utf8')
    expect(codigos.length).toBeGreaterThanOrEqual(3)
    expect(codigos.filter((c) => seed.includes(`VT-${c.split(' ')[1]}`))).toEqual([])
  })

  // Un código de verdad se arma sin I, O, 0 ni 1: con una de ellas, ninguno puede llegar a ser el del ejemplo.
  it('no los puede tener ningún equipo nuevo', () => {
    const alfabeto = fs.readFileSync('../src/VitaeTech.Api/Inventario/EquiposController.cs', 'utf8').match(/"([A-Z2-9]{20,})"/)[1]
    expect(alfabeto).not.toMatch(/[IO01]/)
    expect(codigos.filter((c) => [...c.split(' ')[1]].every((letra) => alfabeto.includes(letra)))).toEqual([])
  })
})
