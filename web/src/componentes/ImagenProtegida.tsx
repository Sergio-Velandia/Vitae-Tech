import { SesionTerminada } from '../api/errores.ts'
import type { ArchivoEnPantalla } from '../utilidades/useArchivo.ts'

interface PropsImagen {
  archivo: ArchivoEnPantalla
  alt: string
  cargando: string
  fallo: string
  className?: string
}

/** Una imagen que llegó con el token. Mientras carga reserva su lugar; si falla lo dice con texto. */
export function ImagenProtegida({ archivo, alt, cargando, fallo, className = '' }: PropsImagen) {
  if (archivo.estado === 'listo') return <img src={archivo.url} alt={alt} className={className} />
  if (archivo.estado === 'error' && archivo.error instanceof SesionTerminada) return null
  return (
    <p className="text-secundario" aria-live="polite">
      {archivo.estado === 'cargando' ? cargando : fallo}
    </p>
  )
}
