// Lo que se ve al abrir un evento, según su tipo.
import type { EventoHistorial } from '../../api/tipos.ts'
import { esObjeto } from './correccion.ts'
import { DetalleCambio } from './DetalleCambio.tsx'
import { DetalleCorreccion } from './DetalleCorreccion.tsx'
import { DetalleServicio } from './DetalleServicio.tsx'
import { DetalleTraslado } from './DetalleTraslado.tsx'
import { Texto } from './Texto.tsx'

export function DetalleEvento({ evento, porId }: { evento: EventoHistorial; porId: Map<string, EventoHistorial> }) {
  switch (evento.tipo) {
    case 'alta':
      return (
        <>
          <p className="mt-1">Registro del equipo en Vitae Tech.</p>
          <Texto nombre="Qué le pasaba al equipo">{evento.queLePasa}</Texto>
        </>
      )
    case 'confirmacion':
      return (
        <p className="mt-1">
          {evento.versionAnterior == null
            ? 'El técnico revisó el registro y activó el equipo.'
            : esObjeto(evento.versionAnterior) && evento.versionAnterior.ficha === null
              ? 'El técnico revisó el registro, completó la ficha técnica y activó el equipo.'
              : 'El técnico revisó el registro, ajustó algunos datos y activó el equipo.'}
        </p>
      )
    case 'rechazo':
    case 'baja':
      return <Texto nombre="Motivo">{evento.motivo}</Texto>
    case 'servicio':
      return evento.servicio ? <DetalleServicio evento={evento} servicio={evento.servicio} /> : null
    case 'cambio_componente':
      return evento.cambio ? <DetalleCambio evento={evento} cambio={evento.cambio} /> : null
    case 'correccion':
      return evento.correccion ? <DetalleCorreccion correccion={evento.correccion} porId={porId} /> : null
    case 'traslado':
      return <DetalleTraslado evento={evento} />
    default:
      return null
  }
}
