import { LoaderCircle, TriangleAlert } from 'lucide-react'
import type { ButtonHTMLAttributes, ReactNode, Ref } from 'react'
import { Link } from 'react-router'

export type Variante = keyof typeof VARIANTES

interface PropsBoton extends ButtonHTMLAttributes<HTMLButtonElement> {
  ref?: Ref<HTMLButtonElement>
  variante?: Variante
  /** Mientras espera la respuesta: el texto cambia a `textoOcupado` y aparece el icono que gira junto a él. */
  ocupado?: boolean
  textoOcupado?: string
  children: ReactNode
}

const VARIANTES = {
  // Al pasar el puntero, más contraste que en reposo: el color del texto sobre el fondo.
  principal: 'bg-acento text-sobre-acento hover:bg-texto hover:text-fondo',
  secundario: 'border border-borde text-texto hover:border-texto',
  // Rechazar, dar de baja, desactivar: lo que conviene pensar dos veces. Se distingue por el borde grueso y el icono, sin rojo.
  delicada: 'border-2 border-texto bg-panel text-texto hover:bg-texto hover:text-fondo',
} as const

export function Boton({ variante = 'principal', ocupado = false, textoOcupado, children, className = '', type = 'button', ...resto }: PropsBoton) {
  return (
    <button
      {...resto}
      type={type}
      className={`inline-flex min-h-12 items-center justify-center gap-2 rounded-md px-5 py-2 font-semibold ${VARIANTES[variante]} ${className}`}
    >
      {variante === 'delicada' && !ocupado && <IconoDelicado />}
      {ocupado && <LoaderCircle aria-hidden className="giro size-5 shrink-0" />}
      {ocupado && textoOcupado ? textoOcupado : children}
    </button>
  )
}

const IconoDelicado = () => <TriangleAlert aria-hidden className="size-5 shrink-0" />

const CLASES_BOTON = 'inline-flex min-h-12 items-center justify-center gap-2 rounded-md px-5 py-2 font-semibold'

/** Un enlace a otra página con aspecto de botón: abrir un formulario, registrar una etapa. */
export function EnlaceBoton({ a, estado, variante = 'principal', children, className = '' }: {
  a: string
  /** Lo que la otra página recibe sin que vaya en la dirección (location.state). */
  estado?: unknown
  variante?: Variante
  children: ReactNode
  className?: string
}) {
  return (
    <Link to={a} state={estado} className={`${CLASES_BOTON} ${VARIANTES[variante]} ${className}`}>
      {variante === 'delicada' && <IconoDelicado />}
      {children}
    </Link>
  )
}
