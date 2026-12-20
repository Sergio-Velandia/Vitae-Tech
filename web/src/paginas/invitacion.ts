/** La API pide al menos 12 caracteres (AceptarInvitacion). */
export const LONGITUD_MINIMA = 12

/** El token va después de "#token=" en el enlace. El fragmento (#) nunca viaja al servidor ni queda en sus registros. */
export function tokenDelEnlace(hash: string): string | null {
  const token = new URLSearchParams(hash.replace(/^#/, '')).get('token')
  return token && /^[A-Za-z0-9_-]{16,200}$/.test(token) ? token : null
}
