import { Info } from 'lucide-react'
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { obtenerUsuario, pedirSinSesion } from '../api/cliente.ts'
import { useSesion } from '../sesion/contexto.ts'
import { borrarBorradores } from '../utilidades/borrador.ts'
import { horaColombia } from '../utilidades/formato.ts'

/** Lo que responde GET /api/demo. Si `reiniciadaEn` cambia, hubo un reinicio. */
export interface EstadoDemo {
  reiniciadaEn: string
  reiniciaEn: string
}

/** Cada cuánto se pregunta, como mucho y como poco. Así el aviso no depende de que el reloj de este equipo esté bien. */
const CADA_MS = 60_000
const MINIMO_MS = 15_000
/** El reinicio tarda cerca de un segundo; se pregunta un poco después de la hora anunciada. */
const MARGEN_MS = 3_000

/** La hora del próximo reinicio. Al notar que ya pasó uno, llama a `alReiniciarse`. */
function useEstadoDemo(alReiniciarse: () => void): EstadoDemo | null {
  const [estado, setEstado] = useState<EstadoDemo | null>(null)
  const avisar = useRef(alReiniciarse)
  useEffect(() => {
    avisar.current = alReiniciarse
  })

  useEffect(() => {
    let temporizador: ReturnType<typeof setTimeout> | undefined
    let vigente = true
    let conocido: string | null = null

    async function preguntar() {
      clearTimeout(temporizador)
      let espera = CADA_MS
      try {
        const nuevo = await pedirSinSesion<EstadoDemo>('/api/demo')
        if (!vigente) return
        setEstado(nuevo)
        if (conocido !== null && conocido !== nuevo.reiniciadaEn) avisar.current()
        conocido = nuevo.reiniciadaEn
        espera = Math.max(MINIMO_MS, Math.min(CADA_MS, Date.parse(nuevo.reiniciaEn) - Date.now() + MARGEN_MS))
      } catch {
        // Sin conexión o con la API ocupada: el aviso conserva la última hora y se vuelve a preguntar.
      }
      if (vigente) temporizador = setTimeout(() => void preguntar(), espera)
    }

    // El celular detiene los temporizadores de una pestaña que no se ve.
    const alVolver = () => {
      if (document.visibilityState === 'visible') void preguntar()
    }
    void preguntar()
    document.addEventListener('visibilitychange', alVolver)
    return () => {
      vigente = false
      clearTimeout(temporizador)
      document.removeEventListener('visibilitychange', alVolver)
    }
  }, [])

  return estado
}

/**
 * El aviso fijo de la demo: arriba, en todas las páginas y siempre a la vista. Quien prueba la demo comparte los datos con otras personas, así
 * que tiene que saberlo antes de escribir.
 */
export function AvisoDemo() {
  const { estado: sesion } = useSesion()
  const demo = useEstadoDemo(() => {
    // Lo escrito a medias era sobre datos que ya no existen.
    borrarBorradores()
    // La sesión también se borró: al preguntar por ella, la app lleva a la persona a la entrada y le explica qué pasó.
    if (sesion.tipo === 'activa') void obtenerUsuario().catch(() => {})
  })

  const barra = useRef<HTMLElement>(null)
  useLayoutEffect(() => {
    const elemento = barra.current
    if (!elemento) return
    const raiz = document.documentElement
    // Lo que ocupa cambia con el ancho y con el tamaño de la letra: de eso depende dónde queda lo demás que se fija arriba.
    const medir = () => raiz.style.setProperty('--alto-aviso', `${elemento.offsetHeight}px`)
    medir()
    const observador = new ResizeObserver(medir)
    observador.observe(elemento)
    return () => {
      observador.disconnect()
      raiz.style.removeProperty('--alto-aviso')
    }
  }, [])

  return (
    <aside ref={barra} aria-label="Aviso de la demo" className="sticky top-0 z-30 border-b-2 border-acento bg-panel">
      <p className="mx-auto flex max-w-6xl gap-2 px-4 py-2 text-sm sm:px-6">
        <Info aria-hidden className="mt-0.5 size-4 shrink-0" />
        <span>
          <strong className="font-semibold">Demo pública:</strong> otras personas ven lo que escribes, así que no pongas datos reales.
          {demo && (
            <>
              {' '}
              Todo se borra a las <time dateTime={demo.reiniciaEn}>{horaColombia(demo.reiniciaEn)}</time>, hora de Colombia.
            </>
          )}
        </span>
      </p>
    </aside>
  )
}
