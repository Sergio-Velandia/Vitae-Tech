import { useState, type FormEvent, type ReactNode } from 'react'
import { Aviso } from '../../../componentes/Aviso.tsx'
import { Boton } from '../../../componentes/Boton.tsx'
import { Casilla } from '../../../componentes/Controles.tsx'
import { mensajeDeFallo } from '../usuarios/comun.ts'
import { errorDe } from './comun.ts'

interface PropsConfirmacion {
  id: string
  /** Lo que se borra, para la casilla. */
  children: ReactNode
  boton: string
  /** Lo que no se hizo, si falla: "borró la cuenta". */
  accion: string
  alConfirmar: () => Promise<void>
  /** Si el motivo de la solicitud repite el dato: se corrige en su sección. */
  alRepetirMotivo?: (mensaje: string) => void
}

/** Un borrado que no se puede deshacer: la casilla empieza sin marcar y el botón no hace nada sin ella. */
export function ConfirmarBorrado({ id, children, boton, accion, alConfirmar, alRepetirMotivo }: PropsConfirmacion) {
  const [marcada, setMarcada] = useState(false)
  const [falta, setFalta] = useState(false)
  const [ocupado, setOcupado] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function enviar(evento: FormEvent) {
    evento.preventDefault()
    if (ocupado) return
    setError(null)
    if (!marcada) {
      setFalta(true)
      document.getElementById(id)?.focus()
      return
    }
    setOcupado(true)
    try {
      await alConfirmar()
    } catch (fallo) {
      const motivo = errorDe(fallo, 'Motivo')
      if (motivo && alRepetirMotivo) alRepetirMotivo(motivo)
      else setError(mensajeDeFallo(fallo, accion))
    }
    setMarcada(false)
    setOcupado(false)
  }

  return (
    <form noValidate onSubmit={(evento) => void enviar(evento)} className="mt-4 space-y-3">
      <Casilla
        id={id}
        marcada={marcada}
        alCambiar={(valor) => {
          setMarcada(valor)
          setFalta(false)
        }}
        error={falta && !marcada ? 'Marca la casilla para confirmar.' : undefined}
      >
        {children}
      </Casilla>
      <Aviso>{error}</Aviso>
      <Boton type="submit" variante="delicada" ocupado={ocupado} textoOcupado="Borrando…">
        {boton}
      </Boton>
    </form>
  )
}
