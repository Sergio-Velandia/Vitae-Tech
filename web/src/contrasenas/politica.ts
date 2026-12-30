// La misma regla de la API (Usuarios/PoliticaContrasena.cs), para avisar mientras se escribe: la que decide es la API. Las dos se prueban
// con tests/casos-contrasena.json.
import lista from './comunes.txt?raw'

export const LONGITUD_MINIMA = 12

export const MENSAJES = {
  corta: 'La contraseña debe tener al menos 12 caracteres.',
  nombre: 'Lleva tu nombre. Es de lo primero que alguien probaría: usa otras palabras.',
  correo: 'Lleva una parte de tu correo. Es de lo primero que alguien probaría: usa otras palabras.',
  aplicacion: 'Lleva el nombre de esta aplicación. Es de lo primero que alguien probaría aquí: usa otras palabras.',
  repetida: 'Repite lo mismo varias veces, y eso se adivina rápido. Usa palabras distintas.',
  secuencia: 'Lleva una secuencia, como 1234, abcd o qwerty. Se prueban primero: quítala.',
  comun: 'Solo junta palabras o claves muy usadas, y esas se prueban primero. Agrega palabras menos comunes.',
}
export type Falla = keyof typeof MENSAJES

const TECLADO = ['qwertyuiop', 'asdfghjkl', 'zxcvbnm']
const COMUNES = lista.split(/\r?\n/).filter(Boolean).sort((a, b) => b.length - a.length)
const DISFRACES: Record<string, string> = { '0': 'o', '1': 'i', '!': 'i', '3': 'e', '4': 'a', '@': 'a', '5': 's', $: 's', '7': 't' }

const normalizar = (texto: string) => texto.normalize('NFD').replace(/\p{Mn}/gu, '').toLowerCase()
const sinDisfraz = (texto: string) => [...texto].map((c) => DISFRACES[c] ?? c).join('')
const trozos = (texto: string) => texto.split(/[^a-z0-9]+/).filter(Boolean)

function tieneSecuencia(texto: string) {
  for (let i = 0; i + 4 <= texto.length; i++) {
    const trozo = texto.slice(i, i + 4)
    const [a, b, c, d] = [0, 1, 2, 3].map((n) => trozo.charCodeAt(n)) as [number, number, number, number]
    const paso = b - a
    if (Math.abs(paso) <= 1 && /^[a-z0-9]+$/.test(trozo) && c - b === paso && d - c === paso) return true
  }
  return TECLADO.some((fila) =>
    Array.from({ length: fila.length - 4 }, (_, i) => fila.slice(i, i + 5)).some((tramo) => texto.includes(tramo) || texto.includes([...tramo].reverse().join(''))),
  )
}

/** Lo que queda al quitar las palabras comunes, y cuántas se quitaron. */
function sinComunes(texto: string) {
  let quitadas = 0
  const resto = COMUNES.reduce((queda, palabra) => {
    const partes = queda.split(palabra)
    quitadas += partes.length - 1
    return partes.join(' ')
  }, texto)
  return { resto, quitadas }
}

const soloComunes = (texto: string) => {
  const { resto, quitadas } = sinComunes(texto)
  return quitadas > 0 && resto.replace(/[^a-z]/g, '').length < 5
}

/** Por qué no sirve, o null. En la invitación no se sabe el nombre ni el correo: eso lo revisa la API al guardar. */
export function revisarContrasena(contrasena: string, nombre = '', correo = ''): Falla | null {
  if (contrasena.length < LONGITUD_MINIMA) return 'corta'
  const simple = normalizar(contrasena)
  const formas = [simple, sinDisfraz(simple)]
  const lleva = (dato: string) => formas.some((forma) => forma.includes(dato))

  const palabras = trozos(simple)
  if (trozos(normalizar(nombre)).some((n) => (n.length >= 4 ? lleva(n) : n.length === 3 && palabras.includes(n)))) return 'nombre'
  const arroba = correo.lastIndexOf('@')
  const usuario = normalizar(arroba < 0 ? correo : correo.slice(0, arroba))
  const dominio = arroba < 0 ? [] : normalizar(correo.slice(arroba + 1)).split('.').slice(0, -1)
  if ([...trozos(usuario), usuario, ...dominio].some((c) => c.length >= 4 && lleva(c))) return 'correo'
  if (lleva('vitae')) return 'aplicacion'
  if (/^(.+?)\1+$/s.test(simple) || new Set(simple).size < 5) return 'repetida'
  if (tieneSecuencia(simple)) return 'secuencia'
  return formas.some(soloComunes) ? 'comun' : null
}

export type Fuerza = 1 | 2 | 3 | 4

/**
 * Un estimado, solo para mostrar. Cuenta lo que de verdad cuesta adivinar: una palabra muy usada vale como dos letras, los números
 * solos valen la mitad y repetir los mismos caracteres no suma. Un símbolo cuenta como cualquier letra: poner uno no la vuelve fuerte.
 */
export function medirFuerza(contrasena: string): Fuerza {
  if (revisarContrasena(contrasena)) return 1
  const { resto, quitadas } = sinComunes(normalizar(contrasena))
  const letras = resto.replace(/\s/g, '')
  const largo = letras.replace(/\d/g, '').length + letras.replace(/\D/g, '').length / 2 + quitadas * 2
  const cuenta = Math.min(largo, new Set(letras).size * 2)
  return cuenta < 12 ? 2 : cuenta < 18 ? 3 : 4
}
