// Borradores de formularios en la pestaña (sessionStorage): si el celular recarga o la sesión vence a mitad de un
// diagnóstico largo, lo escrito sigue ahí. Cada borrador es de un usuario, para que otra persona que inicie sesión en
// la misma pestaña no vea lo que escribió la anterior. Se borran al enviar y al cerrar sesión.
import { useEffect, useRef, useState } from 'react'

const PREFIJO = 'vitae-borrador:'

const claveDe = (usuarioId: string, clave: string) => `${PREFIJO}${usuarioId}:${clave}`

function leer<V extends object>(clave: string, inicial: V): V | null {
  try {
    const guardado: unknown = JSON.parse(sessionStorage.getItem(clave) ?? 'null')
    if (typeof guardado !== 'object' || guardado === null) return null
    // Solo los campos que el formulario conoce, con el mismo tipo: un borrador viejo no rompe el formulario.
    const valores = { ...inicial }
    for (const [campo, valor] of Object.entries(guardado)) {
      if (campo in inicial && typeof valor === typeof (inicial as Record<string, unknown>)[campo]) {
        ;(valores as Record<string, unknown>)[campo] = valor
      }
    }
    return valores
  } catch {
    return null
  }
}

export function useBorrador<V extends object>(usuarioId: string, clave: string | null, inicial: V) {
  const completa = clave ? claveDe(usuarioId, clave) : null
  const [recuperado, setRecuperado] = useState(() => (completa ? leer(completa, inicial) !== null : false))
  const [valores, setValores] = useState<V>(() => (completa ? (leer(completa, inicial) ?? inicial) : inicial))
  const inicialRef = useRef(inicial)
  const activo = useRef(true)

  useEffect(() => {
    if (!completa || !activo.current) return
    if (JSON.stringify(valores) === JSON.stringify(inicialRef.current)) sessionStorage.removeItem(completa)
    else sessionStorage.setItem(completa, JSON.stringify(valores))
  }, [completa, valores])

  return {
    valores,
    setValores,
    /** Si al abrir el formulario había un borrador. */
    recuperado,
    /** Vuelve a los valores iniciales y borra el borrador. */
    descartar() {
      if (completa) sessionStorage.removeItem(completa)
      setRecuperado(false)
      setValores(inicialRef.current)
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
