// Borradores de formularios en la pestaña (sessionStorage): si el celular recarga o la sesión vence a mitad de un
// diagnóstico largo, lo escrito sigue ahí. Cada borrador es de un usuario, para que otra persona que inicie sesión en
// la misma pestaña no vea lo que escribió la anterior. Se borran al enviar y al cerrar sesión.
//
// El borrador de algo que se edita guarda también sus datos de partida y la versión que tenían. Si al recuperarlo se enviara
// con la versión recién cargada, la API no notaría que lo escrito partía de datos viejos.
import { useEffect, useRef, useState } from 'react'
import type { Partida } from './vigencia.ts'

const PREFIJO = 'vitae-borrador:'

const claveDe = (usuarioId: string, clave: string) => `${PREFIJO}${usuarioId}:${clave}`

const esObjeto = (valor: unknown): valor is Record<string, unknown> => typeof valor === 'object' && valor !== null

/** Solo los campos que el formulario conoce, con el mismo tipo: un borrador viejo no rompe el formulario. */
function completar<V extends object>(inicial: V, guardado: Record<string, unknown>): V {
  const valores = { ...inicial }
  for (const [campo, valor] of Object.entries(guardado)) {
    if (campo in inicial && typeof valor === typeof (inicial as Record<string, unknown>)[campo]) {
      ;(valores as Record<string, unknown>)[campo] = valor
    }
  }
  return valores
}

interface Borrador<V> {
  valores: V
  partida: Partida<V>
}

function leer<V extends object>(clave: string, actual: Partida<V>, conVersion: boolean): Borrador<V> | null {
  try {
    const guardado: unknown = JSON.parse(sessionStorage.getItem(clave) ?? 'null')
    if (!esObjeto(guardado)) return null
    if (!conVersion) return { valores: completar(actual.inicial, guardado), partida: actual }
    const { valores, partida } = guardado
    // Sin su versión no se sabe de qué datos partía: no se puede usar sin arriesgar un cambio ajeno.
    if (!esObjeto(valores) || !esObjeto(partida) || typeof partida.version !== 'number' || !esObjeto(partida.inicial)) return null
    return {
      valores: completar(actual.inicial, valores),
      partida: {
        version: partida.version,
        inicial: completar(actual.inicial, partida.inicial),
        contexto: esObjeto(partida.contexto) ? (partida.contexto as Partida<V>['contexto']) : undefined,
      },
    }
  } catch {
    return null
  }
}

/** `conVersion`: el formulario edita algo que otra persona puede cambiar, y el borrador guarda de qué datos partió. */
export function useBorrador<V extends object>(usuarioId: string, clave: string | null, actual: Partida<V>, conVersion: boolean) {
  const completa = clave ? claveDe(usuarioId, clave) : null
  const [alAbrir] = useState(() => (completa ? leer(completa, actual, conVersion) : null))
  const [recuperado, setRecuperado] = useState(alAbrir !== null)
  const [valores, setValores] = useState<V>(alAbrir?.valores ?? actual.inicial)
  const [partida, setPartida] = useState<Partida<V>>(alAbrir?.partida ?? actual)
  /** Lo último que respondió la API, para "Empezar de cero". */
  const masNueva = useRef(actual)
  const activo = useRef(true)

  useEffect(() => {
    if (!completa || !activo.current) return
    if (JSON.stringify(valores) === JSON.stringify(partida.inicial)) sessionStorage.removeItem(completa)
    else sessionStorage.setItem(completa, JSON.stringify(conVersion ? { valores, partida } : valores))
  }, [completa, conVersion, valores, partida])

  return {
    valores,
    setValores,
    /** Los datos con los que empezó lo que se está escribiendo. */
    partida,
    /** Si al abrir el formulario había un borrador. */
    recuperado,
    /** Sigue sobre datos más nuevos. */
    partirDe(nueva: Partida<V>, nuevos: V) {
      masNueva.current = nueva
      setPartida(nueva)
      setValores(nuevos)
    },
    /** Vuelve a los valores iniciales y borra el borrador. */
    descartar() {
      if (completa) sessionStorage.removeItem(completa)
      setRecuperado(false)
      setPartida(masNueva.current)
      setValores(masNueva.current.inicial)
    },
    /** Después de enviar: borra el borrador y deja de guardar. */
    terminar() {
      activo.current = false
      if (completa) sessionStorage.removeItem(completa)
    },
  }
}

/** Al cerrar sesión: no queda ningún borrador en la pestaña. */
export function borrarBorradores(): void {
  for (const clave of Object.keys(sessionStorage)) {
    if (clave.startsWith(PREFIJO)) sessionStorage.removeItem(clave)
  }
}
