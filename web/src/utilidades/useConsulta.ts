import { useCallback, useEffect, useState } from 'react'
import { pedir, type OpcionesPedido } from '../api/cliente.ts'

export type Consulta<T> =
  | { estado: 'cargando' }
  | { estado: 'lista'; datos: T }
  | { estado: 'error'; error: unknown }

/**
 * Pide `ruta` a la API (con sesión, salvo que se pase `pedirSinSesion`) y la vuelve a pedir si cambia. Una respuesta que llega tarde (la persona ya cambió
 * de página o de búsqueda) se descarta: la petición se cancela al cambiar la ruta o al salir.
 */
export function useConsulta<T>(
  ruta: string,
  pedirla: (ruta: string, opciones: OpcionesPedido) => Promise<T> = pedir<T>,
): [Consulta<T>, () => void] {
  const [resultado, setResultado] = useState<{ clave: string; consulta: Consulta<T> } | null>(null)
  const [intento, setIntento] = useState(0)
  const clave = `${intento} ${ruta}`

  useEffect(() => {
    const control = new AbortController()
    pedirla(ruta, { senal: control.signal }).then(
      (datos) => setResultado({ clave, consulta: { estado: 'lista', datos } }),
      (error: unknown) => {
        if (!control.signal.aborted) setResultado({ clave, consulta: { estado: 'error', error } })
      },
    )
    return () => control.abort()
  }, [ruta, clave, pedirla])

  const reintentar = useCallback(() => setIntento((n) => n + 1), [])
  // Mientras llega la respuesta de la ruta nueva no se muestra la anterior.
  return [resultado?.clave === clave ? resultado.consulta : { estado: 'cargando' }, reintentar]
}
