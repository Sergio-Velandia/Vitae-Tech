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
      <form onSubmit={buscar} className="flex flex-wrap items-end gap-3">
        <div className="min-w-0 flex-1 basis-60">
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
            placeholder={esAdmin ? undefined : 'VT-TREB0001'}
          />
        </div>
        <Boton type="submit" variante="secundario">
          <Search aria-hidden className="size-5" />
          Buscar
        </Boton>
      </form>
    </search>
  )
}
