import { LONGITUD_MINIMA, medirFuerza, type Fuerza } from './politica.ts'

const NOMBRE: Record<Fuerza, string> = {
  1: 'Fácil de adivinar: así no se puede guardar',
  2: 'Aceptable. Con otra palabra mejora mucho',
  3: 'Buena',
  4: 'Muy buena',
}

/**
 * Qué tan difícil es de adivinar, en palabras y con cuatro tramos. Nunca promete más de lo que sabe: es un cálculo aproximado, y no
 * revisa si la contraseña se filtró en otro sitio.
 */
export function BarraDeFuerza({ contrasena }: { contrasena: string }) {
  if (!contrasena) return null
  const faltan = LONGITUD_MINIMA - contrasena.length
  const fuerza = medirFuerza(contrasena)
  return (
    <div className="mt-3">
      <div aria-hidden className="grid grid-cols-4 gap-1.5">
        {[1, 2, 3, 4].map((tramo) => (
          <span key={tramo} className={`h-1.5 rounded-full border ${tramo <= fuerza ? 'border-acento bg-acento' : 'border-borde'}`} />
        ))}
      </div>
      <p aria-live="polite" className="mt-1.5 text-sm">
        {faltan > 0 ? 'Todavía muy corta.' : `${NOMBRE[fuerza]}.`}
      </p>
      <p className="text-sm text-secundario">Es un cálculo aproximado. No la uses en otros sitios.</p>
    </div>
  )
}
