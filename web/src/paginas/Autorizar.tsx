// Lo que ve un cliente mientras le falte autorizar el uso de sus datos, en la dirección a la que iba. La API tampoco le responde nada
// más: esta página no es lo que protege los datos.
import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { pedirSinSesion } from '../api/cliente.ts'
import { ErrorApi, ErrorSinConexion, SesionTerminada } from '../api/errores.ts'
import { autorizarTratamiento, rutaPrivacidad } from '../api/privacidad.ts'
import type { Privacidad } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina, FalloAlEnviar } from '../arranque/EnPagina.tsx'
import { Aviso } from '../componentes/Aviso.tsx'
import { Boton } from '../componentes/Boton.tsx'
import { ComoPedirBorrado } from '../componentes/ComoPedirBorrado.tsx'
import { CasillaDeAutorizacion, FALTA_CASILLA, ResumenDelAviso } from '../componentes/Consentimiento.tsx'
import { Desplegable } from '../componentes/Desplegable.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { TARJETA } from '../componentes/tarjeta.ts'
import { useSesion, useUsuario } from '../sesion/contexto.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'

export function PaginaAutorizar() {
  useTitulo('Autoriza el uso de tus datos')
  const [nombre] = useUsuario().nombre.trim().split(/\s+/)
  const [consulta, reintentar] = useConsulta<Privacidad>(rutaPrivacidad(), pedirSinSesion)
  // Si la API avisa que el texto cambió, se vuelve a leer desde el principio.
  const [cambio, setCambio] = useState(false)
  const pagina = useRef<HTMLDivElement>(null)
  useEffect(() => pagina.current?.querySelector('h1')?.focus(), [])
  return (
    <div ref={pagina} className="mx-auto max-w-lg">
      <p className="mb-1 text-secundario">Hola, {nombre}. Un paso antes de entrar</p>
      <TituloPagina>Autoriza el uso de tus datos</TituloPagina>
      <div className="mt-6">
        <Aviso tipo="informacion">{cambio && 'El aviso cambió mientras lo leías. Léelo y vuelve a marcar la casilla.'}</Aviso>
        {consulta.estado === 'cargando' && <CargaEnPagina texto="Cargando el aviso de privacidad" />}
        {consulta.estado === 'error' && <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />}
        {consulta.estado === 'lista' && (
          <div className={cambio ? 'mt-5' : ''}>
            <Autorizar
              key={consulta.datos.version}
              privacidad={consulta.datos}
              alCambiarElAviso={() => {
                setCambio(true)
                reintentar()
              }}
            />
          </div>
        )}
      </div>
    </div>
  )
}

function Autorizar({ privacidad, alCambiarElAviso }: { privacidad: Privacidad; alCambiarElAviso: () => void }) {
  const { recargarUsuario } = useSesion()
  const [marcada, setMarcada] = useState(false)
  const [error, setError] = useState<string | undefined>()
  const [enviando, setEnviando] = useState(false)
  const [fallo, setFallo] = useState<'sin-conexion' | 'sistema' | null>(null)
  const casilla = useRef<HTMLInputElement>(null)

  async function enviar(evento: FormEvent) {
    evento.preventDefault()
    if (enviando) return
    setFallo(null)
    if (!marcada) {
      setError(FALTA_CASILLA)
      casilla.current?.focus()
      return
    }
    setEnviando(true)
    try {
      await autorizarTratamiento(privacidad.version)
      await recargarUsuario()
    } catch (problema) {
      setEnviando(false)
      if (problema instanceof SesionTerminada) return
      if (problema instanceof ErrorApi && problema.codigo === 'aviso_cambio') alCambiarElAviso()
      else if (problema instanceof ErrorApi) setError(problema.detalle ?? problema.titulo)
      else setFallo(problema instanceof ErrorSinConexion ? 'sin-conexion' : 'sistema')
    }
  }

  return (
    <>
      <TarjetaDeAutorizacion
        alEnviar={(e) => void enviar(e)}
        accion={
          <>
            <CasillaDeAutorizacion
              ref={casilla}
              privacidad={privacidad}
              marcada={marcada}
              alCambiar={(valor) => {
                setMarcada(valor)
                setError(undefined)
              }}
              error={error}
            />
            <Boton type="submit" ocupado={enviando} textoOcupado="Guardando…" className="w-full">
              Autorizar y entrar
            </Boton>
          </>
        }
      >
        <ResumenDelAviso privacidad={privacidad} />
        <FalloAlEnviar fallo={fallo} alCerrar={() => setFallo(null)} />
      </TarjetaDeAutorizacion>
      <SiNoAutoriza privacidad={privacidad}>
        No es obligatorio, pero sin tu autorización no puedes usar la aplicación. Puedes cerrar la sesión y pedir que se borren tus datos.
      </SiNoAutoriza>
    </>
  )
}

/** La tarjeta de autorizar y de crear la contraseña: lo que se lee y, siempre a la vista, la casilla con su botón. */
export function TarjetaDeAutorizacion({ alEnviar, accion, children }: { alEnviar: (evento: FormEvent<HTMLFormElement>) => void; accion: ReactNode; children: ReactNode }) {
  return (
    <form noValidate onSubmit={alEnviar} className={TARJETA}>
      <div className="space-y-5 p-4 pb-3 sm:p-6 sm:pb-3">{children}</div>
      <div className="accion-a-la-vista space-y-3 rounded-b-md border-t border-borde/40 bg-panel px-4 pt-3 pb-4 sm:px-6 sm:pb-6">{accion}</div>
    </form>
  )
}

/** Quien no autoriza no se queda sin salida: cómo pedir el borrado, sin entrar. */
export function SiNoAutoriza({ privacidad, children }: { privacidad: Privacidad; children: string }) {
  return (
    <div className="mt-4">
      <Desplegable titulo="Prefiero no autorizar">
        <p className="mb-5">{children}</p>
        <ComoPedirBorrado privacidad={privacidad} />
      </Desplegable>
    </div>
  )
}
