// Lo que se hace con un servicio desde la línea de vida: imprimir la orden. El técnico elige si solo la copia del cliente
// o las tres. Registrar la etapa siguiente y agregar evidencias van arriba, en las acciones de la ficha.
import { Printer } from 'lucide-react'
import { useId, useRef, useState } from 'react'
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
  const [eligiendo, setEligiendo] = useState(false)
  const idCopias = useId()
  const boton = useRef<HTMLButtonElement>(null)
  const numero = numeroOrden(servicio.numeroOrden)

  async function imprimir(copias: 'cliente' | 'todas') {
    if (abriendo) return
    setAbriendo(copias)
    if (eligiendo) {
      // Los botones de las copias se esconden: el foco vuelve al que los abrió.
      setEligiendo(false)
      boton.current?.focus()
    }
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
      <Boton
        ref={boton}
        variante="secundario"
        ocupado={abriendo !== null}
        textoOcupado="Preparando la orden…"
        aria-expanded={esAdmin ? eligiendo : undefined}
        aria-controls={esAdmin ? idCopias : undefined}
        onClick={() => (esAdmin ? setEligiendo((valor) => !valor) : void imprimir('cliente'))}
      >
        <Printer aria-hidden className="size-5" />
        Imprimir orden
      </Boton>
      {esAdmin && (
        <fieldset id={idCopias} hidden={!eligiendo} className="mt-3">
          <legend className="text-sm text-secundario">¿Qué copias?</legend>
          <div className="mt-2 flex flex-wrap gap-3">
            <Boton variante="secundario" onClick={() => void imprimir('cliente')}>
              Solo la del cliente
            </Boton>
            <Boton variante="secundario" onClick={() => void imprimir('todas')}>
              Cliente, técnico y archivo
            </Boton>
          </div>
        </fieldset>
      )}
      <Aviso>{error}</Aviso>
    </div>
  )
}
