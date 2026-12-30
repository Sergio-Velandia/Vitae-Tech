import type { ReactNode } from 'react'

/** Campos cortos, de a dos por fila en computador y uno debajo del otro en el celular. Los textos largos van fuera, a todo el ancho. */
export function Columnas({ children }: { children: ReactNode }) {
  return <div className="columnas">{children}</div>
}
