import { useEffect, useState } from 'react'
import { pedirArchivo } from '../api/cliente.ts'

export type ArchivoEnPantalla = { estado: 'cargando' } | { estado: 'listo'; url: string } | { estado: 'error'; error: unknown }

/**
 * Trae un archivo protegido con el token y lo muestra con una URL blob: local. La URL de la API nunca llega a un
 * <img>: el navegador la pediría sin el token. La URL blob se libera al cambiar de archivo o al salir.
 */
export function useArchivo(ruta: string | null): ArchivoEnPantalla {
  const [resultado, setResultado] = useState<{ ruta: string; archivo: ArchivoEnPantalla } | null>(null)

  useEffect(() => {
    if (!ruta) return
    const control = new AbortController()
    let url: string | null = null
    pedirArchivo(ruta, control.signal).then(
      ({ contenido }) => {
        if (control.signal.aborted) return
        url = URL.createObjectURL(contenido)
        setResultado({ ruta, archivo: { estado: 'listo', url } })
      },
      (error: unknown) => {
        if (!control.signal.aborted) setResultado({ ruta, archivo: { estado: 'error', error } })
      },
    )
    return () => {
      control.abort()
      if (url) URL.revokeObjectURL(url)
    }
  }, [ruta])

  return resultado?.ruta === ruta ? resultado.archivo : { estado: 'cargando' }
}
