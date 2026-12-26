// El detalle de una corrección: qué se corrigió, por qué, y cómo estaba y cómo quedó.
import type { Correccion, EventoHistorial } from '../../api/tipos.ts'
import { nombreCampo, valorCampo } from '../../utilidades/formato.ts'
import { CampoComparado } from '../TextoComparado.tsx'
import { camposCorregidos, queCorrige, tituloDeFoto } from './correccion.ts'
import { Texto } from './Texto.tsx'

export function DetalleCorreccion({ correccion, porId }: { correccion: Correccion; porId: Map<string, EventoHistorial> }) {
  if (tituloDeFoto(correccion)) return <p className="mt-1">{correccion.motivo}</p>
  const cambios = camposCorregidos(correccion)
  return (
    <>
      <Texto nombre="Qué corrige">{queCorrige(correccion, porId)}</Texto>
      <Texto nombre="Motivo">{correccion.motivo}</Texto>
      {(cambios.length > 0 || correccion.datosPersonales.length > 0) && (
        <dl className="mt-3 grid max-w-prose gap-3">
          {cambios.map(({ clave, antes, ahora }) => (
            <CampoComparado key={clave} nombre={nombreCampo(clave)} antes={valorCampo(clave, antes)} ahora={valorCampo(clave, ahora)} />
          ))}
          {correccion.datosPersonales.map((dato) => (
            <CampoComparado
              key={`personal-${dato.campo}`}
              nombre={nombreCampo(dato.campo)}
              antes={dato.valorAnterior ?? '(vacío)'}
              ahora={dato.valorNuevo ?? '(vacío)'}
            />
          ))}
        </dl>
      )}
    </>
  )
}
