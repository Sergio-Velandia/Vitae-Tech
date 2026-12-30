import { LONGITUD_MINIMA, medirFuerza, type Fuerza } from './politica.ts'

const NOMBRE: Record<Fuerza, string> = {
  1: 'Fácil de adivinar: así no se puede guardar',
  2: 'Aceptable. Con otra palabra mejora mucho',
  3: 'Buena',
  4: 'Muy buena',
}

const COLOR: Record<Fuerza, string> = {
  1: 'border-fuerza-1 bg-fuerza-1',
  2: 'border-fuerza-2 bg-fuerza-2',
  3: 'border-fuerza-3 bg-fuerza-3',
  4: 'border-acento bg-acento',
}

/**
 * Qué tan difícil es de adivinar, en palabras, con cuatro tramos y con un color por nivel: sin ver el color se entiende igual. Nunca
 * promete más de lo que sabe: es un cálculo aproximado, y no revisa si la contraseña se filtró en otro sitio.
 */
export function BarraDeFuerza({ contrasena, rechazada = false }: { contrasena: string; rechazada?: boolean }) {
  if (!contrasena) return null
  const faltan = LONGITUD_MINIMA - contrasena.length
  // La API conoce el nombre y el correo de la persona: si la rechazó, aquí no puede salir como buena.
  const fuerza = rechazada ? 1 : medirFuerza(contrasena)
  return (
    <div className="mt-3">
      <div aria-hidden className="grid grid-cols-4 gap-1.5">
        {[1, 2, 3, 4].map((tramo) => (
          <span key={tramo} className={`h-1.5 rounded-full border ${tramo <= fuerza ? COLOR[fuerza] : 'border-borde'}`} />
        ))}
      </div>
      <p aria-live="polite" className="mt-1.5 text-sm">
        {faltan > 0 ? 'Todavía muy corta.' : `${NOMBRE[fuerza]}.`}
      </p>
      <p className="text-sm text-secundario">Es un cálculo aproximado. No la uses en otros sitios.</p>
    </div>
  )
}
