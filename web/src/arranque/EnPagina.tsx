// La voz del sistema dentro de una página con sesión: carga y fallas al consultar. El encabezado de la app sigue
// arriba; solo cambia el contenido.
import { useEffect, useState } from 'react'
import { ErrorSinConexion, SesionTerminada } from '../api/errores.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'
import { ESPERA_CARGA_MS } from './Pantallas.tsx'
import { BotonArranque, CursorArranque, EnlaceArranque, RecuadroArranque } from './RecuadroArranque.tsx'

export function CargaEnPagina({ texto }: { texto: string }) {
  const [visible, setVisible] = useState(false)
  useEffect(() => {
    const temporizador = setTimeout(() => setVisible(true), ESPERA_CARGA_MS)
    return () => clearTimeout(temporizador)
  }, [])
  if (!visible) return null
  return (
    <RecuadroArranque titulo="Cargando" nivel={2} rol="status">
      <p>
        {texto}
        <CursorArranque />
      </p>
    </RecuadroArranque>
  )
}

/**
 * Una consulta que falló por el sistema: sin conexión o error del servidor. Si la sesión terminó no muestra nada:
 * la app ya está llevando a la persona a iniciar sesión.
 */
export function ErrorEnPagina({ error, alReintentar, nivel = 2 }: { error: unknown; alReintentar: () => void; nivel?: 1 | 2 }) {
  if (error instanceof SesionTerminada) return null
  return error instanceof ErrorSinConexion ? (
    <RecuadroArranque
      nivel={nivel}
      rol="alert"
      titulo="Sin conexión con el servidor"
      acciones={<BotonArranque alPulsar={alReintentar}>Reintentar</BotonArranque>}
    >
      <p>Vitae Tech no recibió respuesta del servidor. Revisa tu conexión y vuelve a intentarlo.</p>
    </RecuadroArranque>
  ) : (
    <RecuadroArranque
      nivel={nivel}
      rol="alert"
      titulo="El sistema tuvo un error"
      acciones={<BotonArranque alPulsar={alReintentar}>Volver a intentar</BotonArranque>}
    >
      <p>La consulta no se completó por una falla del sistema, no por algo que hayas hecho.</p>
      <p>Vuelve a intentarlo. Si se repite, avisa al técnico.</p>
    </RecuadroArranque>
  )
}

/** El QR o el enlace lleva a un equipo que no existe o que esta cuenta no puede ver: la API no dice cuál de los dos. */
export function EquipoNoEncontrado({ codigo }: { codigo: string }) {
  useTitulo('Equipo no encontrado')
  return (
    <RecuadroArranque
      titulo="Equipo no encontrado"
      acciones={<EnlaceArranque a="/equipos">Ir a la lista de equipos</EnlaceArranque>}
    >
      <p>
        No hay un equipo <span translate="no">{codigo}</span> que tu cuenta pueda ver.
      </p>
      <p>Revisa el código en la etiqueta del equipo. Si es de tu empresa, pide acceso al técnico.</p>
    </RecuadroArranque>
  )
}
