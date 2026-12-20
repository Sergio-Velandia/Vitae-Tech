import { LoaderCircle } from 'lucide-react'
import type { ButtonHTMLAttributes, ReactNode } from 'react'

interface PropsBoton extends ButtonHTMLAttributes<HTMLButtonElement> {
  variante?: 'principal' | 'secundario'
  /** Mientras espera la respuesta: el texto cambia a `textoOcupado` y aparece el icono que gira junto a él. */
  ocupado?: boolean
  textoOcupado?: string
  children: ReactNode
}

const VARIANTES = {
  // Al pasar el puntero, más contraste que en reposo: el color del texto sobre el fondo.
  principal: 'bg-acento text-sobre-acento hover:bg-texto hover:text-fondo',
  secundario: 'border border-borde text-texto hover:border-texto',
} as const

export function Boton({ variante = 'principal', ocupado = false, textoOcupado, children, className = '', type = 'button', ...resto }: PropsBoton) {
  return (
    <button
      {...resto}
      type={type}
      className={`inline-flex min-h-12 items-center justify-center gap-2 rounded-md px-5 font-semibold ${VARIANTES[variante]} ${className}`}
    >
      {ocupado && <LoaderCircle aria-hidden className="giro size-5 shrink-0" />}
      {ocupado && textoOcupado ? textoOcupado : children}
    </button>
  )
}
