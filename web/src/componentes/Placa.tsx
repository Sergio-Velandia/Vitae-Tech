/** La placa plateada que lleva pegada un equipo, con su código. Solo en las tarjetas de equipos: en la ficha ya está
 *  la etiqueta completa. No responde al cursor ni parece un botón. */
export function Placa({ children }: { children: string }) {
  return (
    <span className="placa font-mono text-sm font-medium whitespace-nowrap" translate="no">
      {children}
    </span>
  )
}
