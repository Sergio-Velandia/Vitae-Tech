// Lo que se hace con un servicio desde la línea de vida: imprimir la orden (los dos roles) y, para el técnico, las tres
// copias. Registrar la etapa siguiente y agregar evidencias van arriba, en las acciones de la ficha.
import { Printer } from 'lucide-react'
import { useState } from 'react'
import { descargarOrden } from '../api/equipos.ts'
import { ErrorSinConexion, SesionTerminada } from '../api/errores.ts'
import type { Servicio } from '../api/tipos.ts'
import { numeroOrden } from '../utilidades/formato.ts'
import { abrirArchivo } from '../utilidades/guardarArchivo.ts'
import { Aviso } from './Aviso.tsx'
import { Boton } from './Boton.tsx'

export function AccionesDeServicio({ servicio, esAdmin }: { servicio: Servicio; esAdmin: boolean }) {
  const [abriendo, setAbriendo] = useState<'cliente' | 'todas' | null>(null)
  const [error, setError] = useState<string | null>(null)
  const numero = numeroOrden(servicio.numeroOrden)

  async function imprimir(copias: 'cliente' | 'todas') {
    if (abriendo) return
    setAbriendo(copias)
    setError(null)
    try {
      await abrirArchivo(() => descargarOrden(servicio, copias), `orden-${numero}.pdf`)
    } catch (fallo) {
      if (!(fallo instanceof SesionTerminada)) {
        setError(
          fallo instanceof ErrorSinConexion
            ? 'No se abrió la orden porque no hubo respuesta del servidor. Revisa tu conexión y vuelve a intentarlo.'
            : 'No se abrió la orden por una falla del sistema. Vuelve a intentarlo en un momento.',
        )
      }
    } finally {
      setAbriendo(null)
    }
  }

  return (
    <div className="mt-4">
      <div className="flex flex-wrap gap-3">
        <Boton variante="secundario" ocupado={abriendo === 'cliente'} textoOcupado="Preparando la orden…" onClick={() => void imprimir('cliente')}>
          <Printer aria-hidden className="size-5" />
          Imprimir orden
        </Boton>
        {esAdmin && (
          <Boton variante="secundario" ocupado={abriendo === 'todas'} textoOcupado="Preparando las copias…" onClick={() => void imprimir('todas')}>
            Imprimir las tres copias
          </Boton>
        )}
      </div>
      <Aviso>{error}</Aviso>
    </div>
  )
}
