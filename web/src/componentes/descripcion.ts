/** Lo que lee un lector de pantalla con el campo: la ayuda y, si lo hay, el error. */
export function descripcionDe(id: string, pista: string | undefined) {
  return [pista ? `${id}-pista` : null, `${id}-error`].filter(Boolean).join(' ')
}
