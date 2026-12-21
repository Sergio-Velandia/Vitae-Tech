import { useCallback, useEffect, useState } from 'react'
import { obtenerServicioAbierto } from '../api/equipos.ts'
import type { Servicio } from '../api/tipos.ts'
import type { Consulta } from './useConsulta.ts'

/** El servicio en curso del equipo (null si no tiene), como useConsulta: se cancela al salir y se puede reintentar. */
export function useServicioAbierto(equipoId: string): [Consulta<Servicio | null>, () => void] {
  const [resultado, setResultado] = useState<{ clave: string; consulta: Consulta<Servicio | null> } | null>(null)
  const [intento, setIntento] = useState(0)
  const clave = `${intento} ${equipoId}`

  useEffect(() => {
    const control = new AbortController()
    obtenerServicioAbierto(equipoId, control.signal).then(
      (datos) => setResultado({ clave, consulta: { estado: 'lista', datos } }),
      (error: unknown) => {
        if (!control.signal.aborted) setResultado({ clave, consulta: { estado: 'error', error } })
      },
    )
    return () => control.abort()
  }, [equipoId, clave])

  const reintentar = useCallback(() => setIntento((n) => n + 1), [])
  return [resultado?.clave === clave ? resultado.consulta : { estado: 'cargando' }, reintentar]
}
