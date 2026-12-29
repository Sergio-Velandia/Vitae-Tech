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

/** La última sección que ya pasó por la línea de lectura. Al final de la página las últimas no alcanzan a subir hasta ahí: se marca la
 *  que la persona eligió en el índice, si sigue a la vista, o la última. */
export function seccionALaVista(secciones: { id: string; arriba: number }[], linea: number, alFinal: boolean, elegida?: string): string | undefined {
  if (alFinal) return (secciones.find((s) => s.id === elegida && s.arriba >= 0) ?? secciones.at(-1))?.id
  return (secciones.findLast((s) => s.arriba <= linea) ?? secciones[0])?.id
}
