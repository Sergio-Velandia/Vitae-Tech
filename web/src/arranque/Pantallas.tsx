import { useEffect, useState, type ReactNode } from 'react'
import { isRouteErrorResponse, useLocation, useRouteError } from 'react-router'
import { ErrorDeDescarga } from '../partes.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'
import { BotonArranque, CursorArranque, EnlaceArranque, RecuadroArranque } from './RecuadroArranque.tsx'
import { enSegundos } from '../utilidades/formato.ts'

/** Las pantallas del sistema ocupan toda la vista, con el recuadro centrado y del alto de su contenido. */
function PantallaSistema({ children }: { children: ReactNode }) {
  return (
    <main id="contenido" className="flex min-h-[calc(100dvh-var(--alto-aviso))] items-center justify-center px-4 py-10">
      {children}
    </main>
  )
}

/** Cuánto esperar antes de mostrar la carga: si la respuesta llega antes, no aparece y no parpadea nada. */
export const ESPERA_CARGA_MS = 300

export function PantallaCarga({ texto = 'Abriendo Vitae Tech' }: { texto?: string }) {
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
      Hubo demasiadas peticiones seguidas desde esta conexión. Vuelve a intentarlo en {enSegundos(segundos)}.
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

/** Lo que se estaba escribiendo queda en el borrador de la pestaña: recargar no lo pierde. */
function PantallaPorActualizar() {
  useTitulo('Recarga la página')
  return (
    <PantallaSistema>
      <RecuadroArranque titulo="No se pudo abrir esta página" acciones={<BotonArranque alPulsar={recargar}>Recargar la página</BotonArranque>}>
        <p>Puede que haya una versión nueva de Vitae Tech o que se haya cortado la conexión.</p>
        <p>Recarga para continuar. Si estabas llenando un formulario, lo que escribiste sigue ahí; los archivos hay que elegirlos otra vez.</p>
      </RecuadroArranque>
    </PantallaSistema>
  )
}

/** Error al mostrar una ruta (un fallo del código, no de la persona), o una parte de la app que no se pudo descargar. */
export function ErrorDeRuta() {
  const error = useRouteError()
  if (isRouteErrorResponse(error) && error.status === 404) return <PantallaNoEncontrada />
  if (error instanceof ErrorDeDescarga) return <PantallaPorActualizar />
  return <PantallaErrorSistema />
}
