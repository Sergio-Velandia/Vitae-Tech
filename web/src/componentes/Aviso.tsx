import { CircleAlert, Info } from 'lucide-react'
import type { ReactNode } from 'react'

/**
 * Mensaje de un formulario completo (no de un campo): credenciales incorrectas, límite de intentos, sesión terminada.
 * En los colores de la base. La región existe siempre, vacía o no, para que los lectores de pantalla anuncien el
 * mensaje cuando aparece.
 */
export function Aviso({ tipo = 'error', children }: { tipo?: 'error' | 'informacion'; children?: ReactNode }) {
  const Icono = tipo === 'error' ? CircleAlert : Info
  return (
    <div aria-live="polite" aria-atomic="true">
      {children && (
        <div className={`flex gap-2.5 rounded-md border bg-panel p-3 ${tipo === 'error' ? 'border-texto' : 'border-borde'}`}>
          <Icono aria-hidden className="mt-0.5 size-5 shrink-0" />
          <div className="min-w-0 wrap-anywhere">{children}</div>
        </div>
      )}
    </div>
  )
}
