// El detalle de un traslado. La empresa que recibe el equipo ve cómo llegó; de dónde vino y por qué, solo el técnico.
import { rutaTraslados } from '../../api/equipos.ts'
import type { EventoHistorial, TrasladoReservado } from '../../api/tipos.ts'
import { ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { BotonPdfDelTraslado } from '../BotonPdfDelTraslado.tsx'
import { useLinea } from './contexto.ts'
import { Texto } from './Texto.tsx'

export function DetalleTraslado({ evento }: { evento: EventoHistorial }) {
  const { equipo, esAdmin } = useLinea()
  return (
    <>
      {!esAdmin && (
        <p className="mt-1 max-w-prose">El equipo llegó a esta empresa. Lo que se registró antes, cuando estuvo en otra, no se muestra.</p>
      )}
      <Texto nombre="Cómo llegó">{evento.traslado?.diagnostico}</Texto>
      {esAdmin && <Reservado equipoId={equipo.id} trasladoId={evento.id} />}
    </>
  )
}

function Reservado({ equipoId, trasladoId }: { equipoId: string; trasladoId: string }) {
  const [consulta, reintentar] = useConsulta<TrasladoReservado[]>(rutaTraslados(equipoId))
  if (consulta.estado === 'error') return <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
  const traslado = consulta.estado === 'lista' ? consulta.datos.find((t) => t.id === trasladoId) : undefined
  if (!traslado) return null
  return (
    <section aria-label="Solo para el técnico" className="mt-5 max-w-prose rounded-md border border-dashed border-borde p-4">
      <h4 className="font-semibold">Solo para el técnico</h4>
      <Texto nombre="Pasó de">{traslado.empresaOrigenNombre}</Texto>
      <Texto nombre="A">{traslado.empresaDestinoNombre}</Texto>
      <Texto nombre="Motivo">{traslado.motivo}</Texto>
      <BotonPdfDelTraslado traslado={traslado} className="mt-4" />
    </section>
  )
}
