import { useEffect } from 'react'

/** Título de la pestaña: el de la página y el nombre de la aplicación. */
export function useTitulo(titulo: string): void {
  useEffect(() => {
    document.title = `${titulo} – Vitae Tech`
  }, [titulo])
}
