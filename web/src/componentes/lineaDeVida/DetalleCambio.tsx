// El detalle de un cambio de componente, también el de una pieza que se movió entre dos equipos.
import { Link } from 'react-router'
import { rutaFicha } from '../../api/equipos.ts'
import type { CambioComponente, EventoHistorial } from '../../api/tipos.ts'
import { nombreCampo, numeroOrden } from '../../utilidades/formato.ts'
import { useCorregible, useLinea } from './contexto.ts'
import { EnlaceCorregir, Texto } from './Texto.tsx'

/** Un cambio hecho en otro equipo que se llevó una pieza de este o le dejó una. Se corrige desde el otro. */
function PiezaMovida({ cambio, salio }: { cambio: CambioComponente; salio: boolean }) {
  return (
    <>
      <p className="mt-1">
        {cambio.componente}. {salio ? 'Pasó a' : 'Vino de'}{' '}
        {/* Si el otro equipo hoy es de otra empresa, la API no dice cuál es. */}
        {cambio.equipoCodigo !== null && cambio.numeroOrden !== null ? (
          <>
            <Link to={rutaFicha({ codigoQr: cambio.equipoCodigo })} className="font-mono underline underline-offset-4">
              {cambio.equipoCodigo}
            </Link>{' '}
            en el servicio N.º {numeroOrden(cambio.numeroOrden)} de ese equipo.
          </>
        ) : (
          'otro equipo, en un servicio de ese equipo.'
        )}
      </p>
      <Texto nombre="Pieza">{salio ? cambio.despues : cambio.antes}</Texto>
    </>
  )
}

export function DetalleCambio({ evento, cambio }: { evento: EventoHistorial; cambio: CambioComponente }) {
  const { equipo } = useLinea()
  const ficha = useCorregible()
  if (cambio.equipoCodigo !== equipo.codigoQr) {
    return <PiezaMovida cambio={cambio} salio={cambio.equipoOrigenCodigo === equipo.codigoQr} />
  }
  return (
    <>
      <p className="mt-1">
        {cambio.componente} ({cambio.clase === 'hardware' ? 'hardware' : 'software'})
        {cambio.numeroOrden !== null && `, en el servicio N.º ${numeroOrden(cambio.numeroOrden)}`}.
        {cambio.corregido && ' Se corrigió después: la corrección está en la línea de vida.'}
      </p>
      <Texto nombre="Antes">{cambio.antes}</Texto>
      <Texto nombre="Después">{cambio.despues}</Texto>
      <Texto nombre="Ficha actualizada">{cambio.campoFicha ? nombreCampo(cambio.campoFicha) : null}</Texto>
      <Texto nombre="La pieza salió de">{cambio.equipoOrigenCodigo}</Texto>
      <Texto nombre="La pieza fue a">{cambio.equipoDestinoCodigo}</Texto>
      {ficha && <EnlaceCorregir a={`${ficha}/cambios/${evento.id}/corregir`}>Corregir este cambio</EnlaceCorregir>}
    </>
  )
}
