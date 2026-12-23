import type { ReactNode } from 'react'

/** Una lista sin nada que mostrar: qué es, por qué está vacía y cómo seguir. En la base: no es una falla del sistema. */
export function EstadoVacio({ titulo, children, accion }: { titulo: string; children: ReactNode; accion?: ReactNode }) {
  return (
    <section aria-live="polite" className="max-w-prose border-l-2 border-borde py-1 pl-4">
      <h2 className="text-xl font-semibold">{titulo}</h2>
      <div className="mt-1 space-y-1 text-secundario">{children}</div>
      {accion && <div className="mt-4">{accion}</div>}
    </section>
  )
}
