// La política llega de la API en un solo texto. Aquí se parte en secciones para el índice.

export interface SeccionPolitica {
  id: string
  titulo: string
  /** El nombre corto del índice. */
  corto: string
  texto: string
}

export interface PoliticaPartida {
  /** Las notas del comienzo ("Borrador, pendiente de…"): van junto a la versión. */
  notas: string[]
  introduccion: string
  secciones: SeccionPolitica[]
}

const CORTOS: Record<string, string> = {
  '1. Quién es el responsable': '1. Responsable',
  '2. Qué datos se tratan': '2. Qué datos',
  '3. Para qué se usan': '3. Para qué',
  '4. Quién los ve': '4. Quién los ve',
  '5. Qué se guarda en tu navegador': '5. En tu navegador',
  '6. Tus derechos': '6. Tus derechos',
  '7. Cómo ejercerlos': '7. Cómo ejercerlos',
  '8. Qué pasa cuando pides que se borren tus datos': '8. Borrado',
  '9. Cómo se protegen': '9. Protección',
  '10. Cuánto tiempo se conservan': '10. Cuánto tiempo',
  '11. Cambios a esta política': '11. Cambios',
}

export function partirPolitica(texto: string): PoliticaPartida {
  const [comienzo = '', ...resto] = `\n${texto}`.split(/\n## /)
  const bloques = comienzo.split(/\n{2,}/).map((b) => b.trim()).filter(Boolean)
  return {
    notas: bloques.filter((b) => b.startsWith('> ')).map((b) => b.replace(/^> /gm, '').replaceAll('\n', ' ')),
    introduccion: bloques.filter((b) => !b.startsWith('> ')).join('\n\n'),
    secciones: resto.map((seccion, i) => {
      const [titulo = '', ...lineas] = seccion.split('\n')
      return { id: `seccion-${i + 1}`, titulo, corto: CORTOS[titulo] ?? titulo, texto: lineas.join('\n').trim() }
    }),
  }
}

/**
 * A qué altura de la pantalla se cuenta que una sección se está leyendo: a dos quintos de arriba. Las últimas no alcanzan a subir hasta ahí,
 * así que en la última pantalla la línea baja a su encuentro y llega al borde de abajo cuando ya no hay más que bajar.
 */
export function lineaDeLectura(alto: number, restante: number): number {
  const parte = 0.4
  return alto * (parte + (1 - parte) * (1 - Math.min(1, restante / alto)))
}

/** La última sección que ya pasó por la línea de lectura; antes de la primera, la primera. */
export function seccionALaVista(secciones: { id: string; arriba: number }[], linea: number): string | undefined {
  return (secciones.findLast((s) => s.arriba <= linea) ?? secciones[0])?.id
}
