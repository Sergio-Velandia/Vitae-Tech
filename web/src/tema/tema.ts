export type Tema = 'oscuro' | 'claro'

const CLAVE = 'vitae-tema'

/** El tema elegido antes en este navegador; el oscuro si nunca se eligió. public/tema.js hace lo mismo al cargar. */
export function temaGuardado(): Tema {
  try {
    return localStorage.getItem(CLAVE) === 'claro' ? 'claro' : 'oscuro'
  } catch {
    return 'oscuro'
  }
}

export function aplicarTema(tema: Tema): void {
  const raiz = document.documentElement
  raiz.dataset.tema = tema
  try {
    localStorage.setItem(CLAVE, tema)
  } catch {
    // Sin localStorage el tema dura hasta recargar.
  }
  // La barra del navegador en el celular toma el color del fondo del tema.
  const fondo = getComputedStyle(raiz).getPropertyValue('--fondo').trim()
  if (fondo) document.querySelector('meta[name="theme-color"]')?.setAttribute('content', fondo)
}
