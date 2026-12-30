// Las cuatro etapas de un servicio en una barra: lo hecho va relleno, la actual con el acento y su nombre en negrita, y lo que
// falta solo con borde. Se lee sin depender del color. Para los lectores de pantalla es una frase: "Etapa 2 de 4, Diagnóstico".
import type { Etapa } from '../api/tipos.ts'
import { ETAPAS, NOMBRE_ETAPA } from '../utilidades/formato.ts'

export function RecorridoServicio({ etapa, className = '' }: { etapa: Etapa; className?: string }) {
  const actual = ETAPAS.indexOf(etapa)
  return (
    <div className={`@container ${className}`}>
      <p className="sr-only">
        Etapa {actual + 1} de {ETAPAS.length}, {NOMBRE_ETAPA[etapa]}.
      </p>
      {/* Columnas según el largo de cada palabra: con cuatro iguales, "Diagnóstico" y "Tratamiento" se tocarían en un celular.
          La letra depende del ancho de la tarjeta, no del de la pantalla: en el panel de 1024 px la tarjeta es más angosta que en un celular. */}
      <div aria-hidden data-recorrido className="grid grid-cols-[repeat(4,auto)] gap-x-1.5">
        {ETAPAS.map((nombre, i) => (
          <div key={nombre}>
            <div
              className={`h-2 rounded-full border ${i < actual ? 'border-secundario bg-secundario' : i === actual ? 'border-acento bg-acento' : 'border-borde'}`}
            />
            <span className={`mt-1 block w-max text-xs @min-[17.5rem]:text-sm ${i === actual ? 'font-semibold' : 'text-secundario'}`}>
              {NOMBRE_ETAPA[nombre]}
            </span>
          </div>
        ))}
      </div>
    </div>
  )
}
