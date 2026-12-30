import { Link } from 'react-router'
import { pedirSinSesion } from '../api/cliente.ts'
import { rutaFicha } from '../api/equipos.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'

/** La etiqueta de un equipo que existe en la demo: la API elige uno que los dos papeles pueden ver. Solo donde hay espacio de sobra. */
export function EtiquetaDeLaDemo() {
  const [consulta] = useConsulta<{ codigo: string; svg: string }>('/api/demo/etiqueta', pedirSinSesion)
  // Sin etiqueta no hay nada que explicar: la entrada funciona igual.
  if (consulta.estado === 'error') return null
  const etiqueta = consulta.estado === 'lista' ? consulta.datos : null
  return (
    <figure className="hidden max-w-md lg:block">
      <div className="aspect-2/1">
        {etiqueta && (
          <img
            src={`data:image/svg+xml,${encodeURIComponent(etiqueta.svg)}`}
            alt={`Etiqueta del equipo ${etiqueta.codigo}, con el código QR que abre su ficha.`}
            width={600}
            height={300}
            className="h-auto w-full"
          />
        )}
      </div>
      <figcaption className="mt-5 text-secundario">
        Cada equipo lleva su etiqueta. Escanéala con el celular para abrir su ficha y todo lo que se le ha hecho
        {etiqueta && (
          <>
            , o{' '}
            <Link to={rutaFicha({ codigoQr: etiqueta.codigo })} className="text-texto underline underline-offset-4">
              ábrela aquí
            </Link>
          </>
        )}
        .
      </figcaption>
    </figure>
  )
}
