// Lo que ve un cliente mientras le falte autorizar el uso de sus datos, en la dirección a la que iba. La API tampoco le responde nada
// más: esta página no es lo que protege los datos.
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { pedirSinSesion } from '../api/cliente.ts'
import { ErrorApi, ErrorSinConexion, SesionTerminada } from '../api/errores.ts'
import { autorizarTratamiento, rutaPrivacidad } from '../api/privacidad.ts'
import type { Privacidad } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina, FalloAlEnviar } from '../arranque/EnPagina.tsx'
import { Aviso } from '../componentes/Aviso.tsx'
import { Boton } from '../componentes/Boton.tsx'
import { ComoPedirBorrado } from '../componentes/ComoPedirBorrado.tsx'
import { Consentimiento, FALTA_CASILLA } from '../componentes/Consentimiento.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { TARJETA } from '../componentes/tarjeta.ts'
import { useSesion } from '../sesion/contexto.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'

export function PaginaAutorizar() {
  useTitulo('Autoriza el uso de tus datos')
  const [consulta, reintentar] = useConsulta<Privacidad>(rutaPrivacidad(), pedirSinSesion)
  // Si la API avisa que el texto cambió, se vuelve a leer desde el principio.
  const [cambio, setCambio] = useState(false)
  const pagina = useRef<HTMLDivElement>(null)
  useEffect(() => pagina.current?.querySelector('h1')?.focus(), [])
  return (
    <div ref={pagina} className="max-w-2xl">
      <TituloPagina>Autoriza el uso de tus datos</TituloPagina>
      <p className="mt-3 text-secundario">Antes de seguir, lee qué datos tuyos se usan y para qué. Es una sola vez, y otra si cambia algo importante.</p>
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
      <form noValidate onSubmit={(e) => void enviar(e)} className="space-y-5">
        <Consentimiento
          ref={casilla}
          privacidad={privacidad}
          marcada={marcada}
          alCambiar={(valor) => {
            setMarcada(valor)
            setError(undefined)
          }}
          error={error}
        />
        <FalloAlEnviar fallo={fallo} alCerrar={() => setFallo(null)} />
        <Boton type="submit" ocupado={enviando} textoOcupado="Guardando…" className="w-full sm:w-auto">
          Autorizar y continuar
        </Boton>
      </form>
      <SiNoAutoriza privacidad={privacidad}>
        No es obligatorio, pero sin tu autorización no puedes usar la aplicación. Puedes cerrar la sesión y pedir que se borren tus datos.
      </SiNoAutoriza>
    </>
  )
}

/** Quien no autoriza no se queda sin salida: cómo pedir el borrado, sin entrar. */
export function SiNoAutoriza({ privacidad, children }: { privacidad: Privacidad; children: string }) {
  return (
    <section aria-labelledby="no-autorizar" className={`mt-10 p-4 sm:p-6 ${TARJETA}`}>
      <h2 id="no-autorizar" className="text-xl font-semibold">
        Si no quieres autorizar
      </h2>
      <p className="mt-3 mb-5">{children}</p>
      <ComoPedirBorrado privacidad={privacidad} nivel={3} />
    </section>
  )
}
