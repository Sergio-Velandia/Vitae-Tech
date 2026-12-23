/**
 * "Vitae Tech" en VT323, como en el banner del README y en la pantalla de carga. Fuera de la voz del sistema, es lo único
 * que va en esa letra. A 25 px (1.5625rem) cada píxel de la fuente mide 1 × 2 px exactos: con otro tamaño, con negrita o con el
 * espaciado cambiado, los bordes se ven borrosos.
 */
export function NombreMarca({ version }: { version?: string }) {
  return (
    <span className="font-arranque text-[1.5625rem]/[1.625rem] font-normal tracking-normal whitespace-nowrap" translate="no">
      Vitae Tech{version && ` v${version}`}
    </span>
  )
}
