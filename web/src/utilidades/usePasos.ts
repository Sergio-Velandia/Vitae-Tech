import { useRef, useState } from 'react'

/**
 * Un formulario largo en pasos: cuál se ve, ir a otro (con el foco en su título) y, si un error está en otro paso,
 * llevar ahí a la persona. `campos` dice qué campos tiene cada paso.
 */
export function usePasos(campos: readonly (readonly string[])[]) {
  const [paso, setPaso] = useState(0)
  const titulo = useRef<HTMLHeadingElement>(null)

  function irA(nuevo: number) {
    setPaso(nuevo)
    setTimeout(() => titulo.current?.focus(), 0)
  }

  function alHallarErrores(claves: string[]) {
    const conError = campos.findIndex((delPaso) => delPaso.some((c) => claves.some((clave) => clave.split('.')[0] === c)))
    if (conError >= 0 && conError !== paso) setPaso(conError)
  }

  return { paso, irA, titulo, alHallarErrores, total: campos.length, campos }
}

export type Pasos = ReturnType<typeof usePasos>
