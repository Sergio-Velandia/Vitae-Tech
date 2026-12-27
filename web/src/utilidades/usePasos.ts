import { useState } from 'react'

/**
 * Un formulario largo en pasos: cuál se ve, ir a otro y, si un error está en otro paso, llevar ahí a la persona. `campos` dice qué
 * campos tiene cada paso. Dónde queda la página al cambiar lo decide `FormularioPorPasos`.
 */
export function usePasos(campos: readonly (readonly string[])[]) {
  const [paso, setPaso] = useState(0)

  function alHallarErrores(claves: string[]) {
    const conError = campos.findIndex((delPaso) => delPaso.some((c) => claves.some((clave) => clave.split('.')[0] === c)))
    if (conError >= 0 && conError !== paso) setPaso(conError)
  }

  return { paso, irA: setPaso, alHallarErrores, total: campos.length, campos }
}

export type Pasos = ReturnType<typeof usePasos>
