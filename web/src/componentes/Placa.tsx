/**
 * La placa plateada que lleva pegada un equipo, con su código: solo en las tarjetas de equipos, porque en la ficha ya está la
 * etiqueta completa. No responde al cursor ni parece un botón. Con `grande` es la "VT" del encabezado, de ancho entero para
 * que el nombre que la sigue empiece en un píxel exacto.
 */
export function Placa({ children, grande = false }: { children: string; grande?: boolean }) {
  return (
    <span className={`placa font-mono font-medium whitespace-nowrap ${grande ? 'min-w-12.5 text-center text-base' : 'text-sm'}`} translate="no">
      {children}
    </span>
  )
}
