import { ChevronRight } from 'lucide-react'
import type { ReactNode } from 'react'

/** Lo que se lee solo si se quiere: el título a la vista y el texto al abrirlo. */
export function Desplegable({ titulo, children }: { titulo: string; children: ReactNode }) {
  return (
    <details className="group">
      <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-1.5 font-semibold underline-offset-4 hover:underline [&::-webkit-details-marker]:hidden">
        <ChevronRight aria-hidden className="size-5 shrink-0 group-open:rotate-90" />
        {titulo}
      </summary>
      <div className="pt-2 pb-3">{children}</div>
    </details>
  )
}
