// Qué cambió entre dos textos, palabra por palabra, para resaltarlo en las correcciones. Sin librerías: la subsecuencia
// común más larga entre las palabras (los espacios viajan con la palabra que los sigue).

export interface Tramo {
  tipo: 'igual' | 'quitado' | 'agregado'
  texto: string
}

export interface Comparacion {
  /** El texto anterior en tramos: igual o quitado. */
  antes: Tramo[]
  /** El texto nuevo en tramos: igual o agregado. */
  ahora: Tramo[]
}

/** Más allá de esto (palabras × palabras) no se compara: se muestran los dos textos completos. */
const CELDAS_MAXIMAS = 1_000_000
/** Si se conserva menos de esta parte de las palabras, resaltar confunde más de lo que ayuda. */
const PARTE_MINIMA_IGUAL = 0.3

/** "Se cambió  la batería." → ["Se ", "cambió  ", "la ", "batería."] */
export function palabras(texto: string): string[] {
  return texto.match(/\s*\S+\s*/g) ?? (texto ? [texto] : [])
}

/** Compara sin tomar en cuenta los espacios de los bordes de cada palabra. */
const clave = (palabra: string) => palabra.trim()

function juntar(tramos: Tramo[]): Tramo[] {
  const juntos: Tramo[] = []
  for (const tramo of tramos) {
    const ultimo = juntos.at(-1)
    if (ultimo && ultimo.tipo === tramo.tipo) ultimo.texto += tramo.texto
    else juntos.push({ ...tramo })
  }
  return juntos
}

/**
 * Los tramos de cada texto, o null si no vale la pena resaltar: textos iguales, demasiado largos o que cambiaron
 * casi por completo.
 */
export function comparar(textoAntes: string, textoAhora: string): Comparacion | null {
  if (textoAntes === textoAhora) return null
  const a = palabras(textoAntes)
  const b = palabras(textoAhora)
  if (a.length === 0 || b.length === 0 || a.length * b.length > CELDAS_MAXIMAS) return null

  // largo[i][j]: la subsecuencia común más larga entre a[i..] y b[j..].
  const columnas = b.length + 1
  const largo = new Uint32Array((a.length + 1) * columnas)
  for (let i = a.length - 1; i >= 0; i--) {
    for (let j = b.length - 1; j >= 0; j--) {
      largo[i * columnas + j] =
        clave(a[i]!) === clave(b[j]!)
          ? largo[(i + 1) * columnas + j + 1]! + 1
          : Math.max(largo[(i + 1) * columnas + j]!, largo[i * columnas + j + 1]!)
    }
  }
  const comunes = largo[0]!
  if (comunes / Math.max(a.length, b.length) < PARTE_MINIMA_IGUAL) return null

  const antes: Tramo[] = []
  const ahora: Tramo[] = []
  let i = 0
  let j = 0
  while (i < a.length && j < b.length) {
    if (clave(a[i]!) === clave(b[j]!)) {
      antes.push({ tipo: 'igual', texto: a[i++]! })
      ahora.push({ tipo: 'igual', texto: b[j++]! })
    } else if (largo[(i + 1) * columnas + j]! >= largo[i * columnas + j + 1]!) {
      antes.push({ tipo: 'quitado', texto: a[i++]! })
    } else {
      ahora.push({ tipo: 'agregado', texto: b[j++]! })
    }
  }
  while (i < a.length) antes.push({ tipo: 'quitado', texto: a[i++]! })
  while (j < b.length) ahora.push({ tipo: 'agregado', texto: b[j++]! })
  return { antes: juntar(antes), ahora: juntar(ahora) }
}
