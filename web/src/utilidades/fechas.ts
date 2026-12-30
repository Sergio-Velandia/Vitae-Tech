// Días sin hora, como la fecha de compra. En los formularios y en la API van como "2026-03-15"; la persona los lee y los escribe como
// "15/03/2026". Las cuentas se hacen en UTC para que la zona horaria del computador nunca corra un día.

export const MESES = [
  'enero', 'febrero', 'marzo', 'abril', 'mayo', 'junio', 'julio', 'agosto', 'septiembre', 'octubre', 'noviembre',
  'diciembre',
] as const
/** Desde el lunes. */
export const DIAS = ['lunes', 'martes', 'miércoles', 'jueves', 'viernes', 'sábado', 'domingo'] as const

const DIA_MS = 24 * 3_600_000
const ISO = /^(\d{4})-(\d{2})-(\d{2})$/
const ESCRITA = /^(\d{1,2})[/.\- ](\d{1,2})[/.\- ](\d{4})$|^(\d{2})(\d{2})(\d{4})$/

const aIso = (ms: number) => new Date(ms).toISOString().slice(0, 10)
const aMs = (iso: string) => Date.parse(`${iso}T00:00:00Z`)

/** Hoy en Colombia, como "2026-12-20". */
export const hoyEnColombia = () => aIso(Date.now() - 5 * 3_600_000)

/** "2026-03-15" si ese día existe. Un año fuera de 1900 a 2100 es un error al escribir. */
function deNumeros(anio: number, mes: number, dia: number): string | null {
  if (anio < 1900 || anio > 2100) return null
  const iso = aIso(Date.UTC(anio, mes - 1, dia))
  return iso === `${anio}-${String(mes).padStart(2, '0')}-${String(dia).padStart(2, '0')}` ? iso : null
}

/** Lo que escribió la persona ("5/3/2026", "05-03-2026", "05032026") como "2026-03-05"; null si no es una fecha. */
export function leerFecha(texto: string): string | null {
  const partes = ESCRITA.exec(texto.trim())
  if (!partes) return null
  const [dia, mes, anio] = partes[1] ? partes.slice(1, 4) : partes.slice(4, 7)
  return deNumeros(Number(anio), Number(mes), Number(dia))
}

export function esFecha(valor: string): boolean {
  const partes = ISO.exec(valor)
  return partes !== null && deNumeros(Number(partes[1]), Number(partes[2]), Number(partes[3])) !== null
}

/** "15/03/2026". Lo que no es una fecha se deja como está: es lo que la persona alcanzó a escribir. */
export const escribirFecha = (valor: string) => (esFecha(valor) ? valor.split('-').reverse().join('/') : valor)

/** El error de lo escrito en un campo de fecha; vacío no es un error. */
export function errorDeFecha(valor: string): string | undefined {
  if (!valor || esFecha(valor)) return undefined
  return ESCRITA.test(valor.trim()) ? 'Esa fecha no existe. Revisa el día, el mes y el año.' : 'Escribe la fecha como día/mes/año, por ejemplo 15/03/2026.'
}

/** El día y la hora de "2026-11-30T15:00". El día puede ser lo que la persona alcanzó a escribir. */
export function separarHora(valor: string): [fecha: string, hora: string] {
  const corte = valor.lastIndexOf('T')
  return corte < 0 ? [valor, ''] : [valor.slice(0, corte), valor.slice(corte + 1)]
}

export function partesDelDia(iso: string) {
  const [anio, mes, dia] = iso.split('-').map(Number) as [number, number, number]
  return { anio, mes: mes - 1, dia }
}

/** 0 es lunes y 6 es domingo. */
export const diaDeLaSemana = (iso: string) => (new Date(aMs(iso)).getUTCDay() + 6) % 7

export const sumarDias = (iso: string, dias: number) => aIso(aMs(iso) + dias * DIA_MS)

/** El mismo día en ese mes o, si no existe, el último: del 31 de enero se pasa al 28 de febrero. */
export function enElMes(iso: string, anio: number, mes: number): string {
  const ultimo = new Date(Date.UTC(anio, mes + 1, 0)).getUTCDate()
  return aIso(Date.UTC(anio, mes, Math.min(partesDelDia(iso).dia, ultimo)))
}

export function sumarMeses(iso: string, meses: number): string {
  const { anio, mes } = partesDelDia(iso)
  const total = anio * 12 + mes + meses
  return enElMes(iso, Math.floor(total / 12), ((total % 12) + 12) % 12)
}

export const entre = (iso: string, min: string | undefined, max: string | undefined) => (min && iso < min ? min : max && iso > max ? max : iso)

/** Las semanas de un mes, desde el lunes. Lo que cae fuera del mes va en null. */
export function semanasDelMes(anio: number, mes: number): (string | null)[][] {
  const primero = aIso(Date.UTC(anio, mes, 1))
  const cuantos = new Date(Date.UTC(anio, mes + 1, 0)).getUTCDate()
  const antes = diaDeLaSemana(primero)
  return Array.from({ length: Math.ceil((antes + cuantos) / 7) }, (_, semana) =>
    Array.from({ length: 7 }, (_vacio, columna) => {
      const n = semana * 7 + columna - antes
      return n >= 0 && n < cuantos ? sumarDias(primero, n) : null
    }),
  )
}

/** "lunes, 2 de marzo de 2026" */
export function diaCompleto(iso: string): string {
  const { anio, mes, dia } = partesDelDia(iso)
  return `${DIAS[diaDeLaSemana(iso)]}, ${dia} de ${MESES[mes]} de ${anio}`
}
