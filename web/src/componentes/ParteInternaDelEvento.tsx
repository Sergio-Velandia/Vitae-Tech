// La parte interna de un evento (notas, precio, minutos) dentro de la línea de vida. Solo existe en la sesión del
// técnico: la ficha no la pide para el cliente y la API tampoco se la daría.
import { EyeOff } from 'lucide-react'
import { Link } from 'react-router'
import { rutaFicha } from '../api/equipos.ts'
import type { Equipo, ParteInterna } from '../api/tipos.ts'
import { duracion, pesos } from '../utilidades/formato.ts'

interface Props {
  equipo: Equipo
  eventoId: string
  /** El título del evento, para la página que la edita ("Servicio N.º 000002"). */
  evento: string
  parte: ParteInterna | undefined
}

export function ParteInternaDelEvento({ equipo, eventoId, evento, parte }: Props) {
  const enlace = `${rutaFicha(equipo)}/eventos/${eventoId}/interno`
  return (
    <section aria-label={`Parte interna de ${evento}`} className="mt-4 max-w-prose rounded-md border border-dashed border-borde p-4">
      <p className="flex items-center gap-2 text-sm font-semibold">
        <EyeOff aria-hidden className="size-4" />
        Parte interna. Solo la ves tú.
      </p>
      {parte ? (
        <dl className="mt-2 grid gap-1">
          {parte.precio != null && <Dato nombre="Precio">{pesos(parte.precio)}</Dato>}
          {parte.minutosInvertidos != null && <Dato nombre="Minutos">{duracion(parte.minutosInvertidos)}</Dato>}
          {parte.notas && <Dato nombre="Notas">{parte.notas}</Dato>}
        </dl>
      ) : (
        <p className="mt-1 text-secundario">Sin notas, precio ni minutos.</p>
      )}
      <Link to={enlace} state={{ evento }} className="mt-2 inline-flex min-h-11 items-center font-semibold underline underline-offset-4">
        {parte ? 'Editar parte interna' : 'Agregar parte interna'}
      </Link>
    </section>
  )
}

function Dato({ nombre, children }: { nombre: string; children: string }) {
  return (
    <div className="flex flex-wrap gap-x-2">
      <dt className="text-secundario">{nombre}:</dt>
      <dd className="whitespace-pre-line break-words">{children}</dd>
    </div>
  )
}
