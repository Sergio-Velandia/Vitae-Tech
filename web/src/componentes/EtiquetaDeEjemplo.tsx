/** Qué es Vitae Tech, sin explicarlo: la etiqueta que va pegada en cada equipo. Solo donde hay espacio de sobra. */
export function EtiquetaDeEjemplo() {
  return (
    <figure className="hidden max-w-md lg:block">
      <img src="/etiqueta-ejemplo.svg" alt="" width={600} height={300} loading="lazy" className="h-auto w-full" />
      <figcaption className="mt-5 text-secundario">
        Cada equipo lleva su etiqueta. Escanéala con el celular para abrir su ficha y todo lo que se le ha hecho.
      </figcaption>
    </figure>
  )
}
