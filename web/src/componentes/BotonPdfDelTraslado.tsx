// El PDF para la empresa que ya no tiene el equipo. Se ofrece al terminar el traslado y después, en su evento.
import { Download } from 'lucide-react'
import { useState } from 'react'
import { descargarPdfDelTraslado } from '../api/equipos.ts'
import { ErrorSinConexion, SesionTerminada } from '../api/errores.ts'
import type { TrasladoReservado } from '../api/tipos.ts'
import { guardarArchivo } from '../utilidades/guardarArchivo.ts'
import { Aviso } from './Aviso.tsx'
import { Boton } from './Boton.tsx'

interface Props {
  traslado: Pick<TrasladoReservado, 'id' | 'empresaOrigenNombre'>
  className?: string
}

export function BotonPdfDelTraslado({ traslado, className = '' }: Props) {
  const [descargando, setDescargando] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function descargar() {
    if (descargando) return
    setDescargando(true)
    setError(null)
    try {
      guardarArchivo(await descargarPdfDelTraslado(traslado), 'historial.pdf')
    } catch (fallo) {
      if (!(fallo instanceof SesionTerminada)) {
        setError(
          fallo instanceof ErrorSinConexion
            ? 'No se descargó el PDF porque no hubo respuesta del servidor. Revisa tu conexión y vuelve a intentarlo.'
            : 'No se descargó el PDF por una falla del sistema. Vuelve a intentarlo en un momento.',
        )
      }
    } finally {
      setDescargando(false)
    }
  }

  return (
    <div className={`flex flex-col items-start gap-2 ${className}`}>
      <Boton variante="secundario" ocupado={descargando} textoOcupado="Preparando el PDF…" onClick={() => void descargar()}>
        <Download aria-hidden className="size-5 shrink-0" />
        <span className="text-left">Descargar el PDF para {traslado.empresaOrigenNombre}</span>
      </Boton>
      <Aviso>{error}</Aviso>
    </div>
  )
}
