// La app y la API rechazan las mismas contraseñas, con las mismas palabras y la misma lista. La API lo prueba con el mismo archivo de casos.
// Va en JavaScript porque lee el disco, y los tipos de Node no están en el proyecto.
import fs from 'node:fs'
import { describe, expect, it } from 'vitest'
import { LONGITUD_MINIMA, MENSAJES, medirFuerza, revisarContrasena } from './politica.ts'

const casos = JSON.parse(fs.readFileSync('../tests/casos-contrasena.json', 'utf8'))
const enLaApi = fs.readFileSync('../src/VitaeTech.Api/Usuarios/PoliticaContrasena.cs', 'utf8')
const lineas = (ruta) => fs.readFileSync(ruta, 'utf8').split(/\r?\n/).filter(Boolean)

describe('la regla de las contraseñas es la de la API', () => {
  it.each(casos.map((c) => [c.contrasena, c]))('«%s»', (_, { contrasena, nombre, correo, falla }) => {
    expect(revisarContrasena(contrasena, nombre, correo)).toBe(falla)
  })

  it('el mínimo, los mensajes y la lista de comunes son iguales', () => {
    expect(enLaApi).toMatch(new RegExp(`Minimo = ${LONGITUD_MINIMA};`))
    const deLaApi = Object.fromEntries([...enLaApi.matchAll(/internal const string (\w+) = "([^"]+)";/g)].map((m) => [m[1].toLowerCase(), m[2]]))
    expect(MENSAJES).toEqual(deLaApi)
    expect(lineas('src/contrasenas/comunes.txt')).toEqual(lineas('../src/VitaeTech.Api/Usuarios/contrasenas-comunes.txt'))
  })
})

describe('la barra de fuerza', () => {
  it('lo que no se puede guardar nunca pasa del primer tramo', () => {
    const rechazadas = casos.filter((c) => c.falla && !c.nombre).map((c) => c.contrasena)
    expect(rechazadas.length).toBeGreaterThan(5)
    expect(rechazadas.filter((c) => medirFuerza(c) !== 1)).toEqual([])
  })

  it('no premia los símbolos ni los números de relleno, sino las palabras', () => {
    expect(medirFuerza('zapato!rojo!!')).toBeLessThan(medirFuerza('zapato rojo canta lejos'))
    expect(medirFuerza('zapatosrojos999999')).toBeLessThanOrEqual(medirFuerza('zapatosrojosverdes'))
    expect(medirFuerza('correcto caballo batería grapa')).toBe(4)
  })
})
