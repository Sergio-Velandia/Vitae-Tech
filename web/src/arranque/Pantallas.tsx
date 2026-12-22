import { useEffect, useState, type ReactNode } from 'react'
import { isRouteErrorResponse, useLocation, useRouteError } from 'react-router'
import { useTitulo } from '../utilidades/useTitulo.ts'
import { BotonArranque, CursorArranque, EnlaceArranque, RecuadroArranque } from './RecuadroArranque.tsx'

/** Las pantallas del sistema ocupan toda la vista, con el recuadro centrado y del alto de su contenido. */
function PantallaSistema({ children }: { children: ReactNode }) {
  return (
    <main id="contenido" className="flex min-h-dvh items-center justify-center px-4 py-10">
      {children}
    </main>
  )
}

/** Cuánto esperar antes de mostrar la carga: si la respuesta llega antes, no aparece y no parpadea nada. */
export const ESPERA_CARGA_MS = 300

export function PantallaCarga({ texto = 'Comprobando la sesión' }: { texto?: string }) {
  const [visible, setVisible] = useState(false)
  useEffect(() => {
    const temporizador = setTimeout(() => setVisible(true), ESPERA_CARGA_MS)
    return () => clearTimeout(temporizador)
  }, [])

  return (
    <PantallaSistema>
      {visible && (
        <RecuadroArranque titulo="Cargando" rol="status">
          <p>
            {texto}
            <CursorArranque />
          </p>
        </RecuadroArranque>
      )}
    </PantallaSistema>
  )
}

const recargar = () => window.location.reload()

export function PantallaSinConexion({ alReintentar }: { alReintentar: () => void }) {
  useTitulo('Sin conexión')
  return (
    <PantallaSistema>
      <RecuadroArranque
        titulo="Sin conexión con el servidor"
        acciones={<BotonArranque alPulsar={alReintentar}>Reintentar</BotonArranque>}
      >
        <p>Vitae Tech no recibió respuesta del servidor: puede que no haya internet o que el servidor no esté disponible.</p>
        <p>Revisa tu conexión y vuelve a intentarlo en unos minutos.</p>
      </RecuadroArranque>
    </PantallaSistema>
  )
}

export function TextoDeEspera({ segundos = 60 }: { segundos: number | undefined }) {
  return (
    <p>
      Hubo demasiadas peticiones seguidas desde esta conexión. Vuelve a intentarlo en {segundos === 1 ? '1 segundo' : `${segundos} segundos`}.
    </p>
  )
}

/** La API pidió esperar (429). No es una falla: pasa, por ejemplo, al recargar muchas veces seguidas. */
export function PantallaEspera({ segundos, alReintentar }: { segundos: number | undefined; alReintentar: () => void }) {
  useTitulo('Espera un momento')
  return (
    <PantallaSistema>
      <RecuadroArranque titulo="Espera un momento" acciones={<BotonArranque alPulsar={alReintentar}>Volver a intentar</BotonArranque>}>
        <TextoDeEspera segundos={segundos} />
      </RecuadroArranque>
    </PantallaSistema>
  )
}

export function PantallaErrorSistema({ alReintentar = recargar }: { alReintentar?: () => void }) {
  useTitulo('Error del sistema')
  return (
    <PantallaSistema>
      <RecuadroArranque
        titulo="El sistema tuvo un error"
        acciones={<BotonArranque alPulsar={alReintentar}>Volver a intentar</BotonArranque>}
      >
        <p>La operación no se completó por una falla del sistema, no por algo que hayas hecho.</p>
        <p>Vuelve a intentarlo. Si se repite, avisa al técnico.</p>
      </RecuadroArranque>
    </PantallaSistema>
  )
}

export function PantallaNoEncontrada() {
  useTitulo('Página no encontrada')
  const { pathname } = useLocation()
  return (
    <PantallaSistema>
      <RecuadroArranque
        titulo="Esta página no existe"
        acciones={<EnlaceArranque a="/equipos">Ir a la lista de equipos</EnlaceArranque>}
      >
        <p>
          La dirección <span className="break-all text-bios-resaltado">{pathname}</span> no lleva a ninguna página de
          Vitae Tech.
        </p>
        <p>Revisa que esté bien escrita o empieza desde la lista de equipos.</p>
      </RecuadroArranque>
    </PantallaSistema>
  )
}

/** Error al mostrar una ruta (un fallo del código, no de la persona). */
export function ErrorDeRuta() {
  const error = useRouteError()
  if (isRouteErrorResponse(error) && error.status === 404) return <PantallaNoEncontrada />
  return <PantallaErrorSistema />
}

/** Estado vacío dentro de una página: qué es, por qué está vacío y cómo empezar. */
export function EstadoVacio({ titulo, children, accion }: { titulo: string; children: ReactNode; accion?: ReactNode }) {
  return (
    <RecuadroArranque titulo={titulo} nivel={2} rol="status" acciones={accion}>
      {children}
    </RecuadroArranque>
  )
}
