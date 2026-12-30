import { Search } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { useUsuario } from '../sesion/contexto.ts'
import { Boton } from './Boton.tsx'
import { Campo } from './Campo.tsx'

/**
 * Buscador de equipos. El técnico busca por cualquier dato que recuerde del equipo; el cliente, por el código de la
 * etiqueta. La diferencia la aplica la API: aquí solo cambian los textos.
 */
export function BuscadorEquipos({ inicial = '', alBuscar }: { inicial?: string; alBuscar: (texto: string) => void }) {
  const esAdmin = useUsuario().rol === 'admin'
  const [texto, setTexto] = useState(inicial)

  function buscar(evento: FormEvent) {
    evento.preventDefault()
    alBuscar(texto.trim())
  }

  return (
    <search className="mt-6 block max-w-xl">
      <form onSubmit={buscar} className="flex items-start gap-2 sm:gap-3">
        <div className="min-w-0 flex-1">
          <Campo
            id="buscar"
            etiqueta={esAdmin ? 'Buscar equipo' : 'Buscar por código'}
            pista={
              esAdmin
                ? 'Por código, serial, marca, modelo, empresa o a quién está asignado.'
                : 'El código VT de la etiqueta, completo o una parte.'
            }
            valor={texto}
            alCambiar={setTexto}
            autoComplete="off"
            autoCapitalize={esAdmin ? 'none' : 'characters'}
            spellCheck={false}
            maxLength={100}
            // Un código que nadie tiene: los de verdad no llevan I, O, 0 ni 1.
            placeholder={esAdmin ? undefined : 'VT-EJEMPLO1'}
          />
        </div>
        {/* A la altura de la caja: la baja lo que mide la etiqueta, 1,5 rem y su margen. En el celular queda solo la lupa; el texto
            sigue siendo su nombre para los lectores de pantalla. */}
        <Boton type="submit" variante="secundario" className="mt-7.5 shrink-0 max-sm:w-12 max-sm:px-0">
          <Search aria-hidden className="size-5 shrink-0" />
          <span className="max-sm:sr-only">Buscar</span>
        </Boton>
      </form>
    </search>
  )
}
