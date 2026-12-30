import { separarHora } from '../utilidades/fechas.ts'
import { CampoFecha } from './CampoFecha.tsx'
import { CLASES_INPUT, Etiqueta, Pista } from './Campo.tsx'
import { Columnas } from './Columnas.tsx'

/** Un momento, como "2026-11-30T15:00": el día va en el calendario y la hora, en el campo de hora del navegador. Es un solo dato, con un solo error. */
export function CampoFechaHora({ id, valor, alCambiar, alSalir, error, pistaHora, max }: {
  id: string
  valor: string
  alCambiar: (valor: string) => void
  alSalir?: () => void
  error?: string | undefined
  pistaHora: string
  max?: string
}) {
  const [fecha, hora] = separarHora(valor)
  return (
    <Columnas>
      <CampoFecha id={id} etiqueta="Fecha" valor={fecha} alCambiar={(nueva) => alCambiar(`${nueva}T${hora}`)} alSalir={alSalir} error={error} max={max} />
      <div>
        <Etiqueta para={`${id}-hora`}>Hora</Etiqueta>
        <input
          id={`${id}-hora`}
          type="time"
          value={hora}
          onChange={(evento) => alCambiar(`${fecha}T${evento.target.value}`)}
          onBlur={alSalir}
          aria-invalid={error && !hora ? true : undefined}
          aria-describedby={`${id}-hora-pista ${id}-error`}
          className={`mt-1.5 ${CLASES_INPUT} border-borde`}
        />
        <Pista id={`${id}-hora`}>{pistaHora}</Pista>
      </div>
    </Columnas>
  )
}
