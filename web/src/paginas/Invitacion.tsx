import { useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { Link, useLocation, useNavigate, useOutletContext } from 'react-router'
import { aceptarInvitacion, consultarInvitacion, pedirSinSesion, type OpcionesPedido } from '../api/cliente.ts'
import { ErrorApi, ErrorSinConexion } from '../api/errores.ts'
import { rutaPrivacidad } from '../api/privacidad.ts'
import type { Privacidad } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import { BotonArranque, RecuadroArranque } from '../arranque/RecuadroArranque.tsx'
import { Boton } from '../componentes/Boton.tsx'
import { CampoContrasena } from '../componentes/Campo.tsx'
import { CasillaDeAutorizacion, FALTA_CASILLA, ResumenDelAviso } from '../componentes/Consentimiento.tsx'
import { TituloPagina, type EnlaceAbierto } from '../componentes/Marcos.tsx'
import { BarraDeFuerza } from '../contrasenas/BarraDeFuerza.tsx'
import { LONGITUD_MINIMA, MENSAJES, revisarContrasena } from '../contrasenas/politica.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'
import { tokenDelEnlace } from './invitacion.ts'
import { enSegundos } from '../utilidades/formato.ts'
import { SiNoAutoriza, TarjetaDeAutorizacion } from './Autorizar.tsx'

function validar(contrasena: string): string | undefined {
  if (!contrasena) return `Escribe una contraseña de al menos ${LONGITUD_MINIMA} caracteres.`
  const faltan = LONGITUD_MINIMA - contrasena.length
  if (faltan > 0) return `Te ${faltan === 1 ? 'falta 1 carácter' : `faltan ${faltan} caracteres`}: la contraseña debe tener al menos ${LONGITUD_MINIMA}.`
  // Aquí no se sabe de quién es el enlace: si lleva su nombre o su correo, lo dice la API al guardar.
  const falla = revisarContrasena(contrasena)
  return falla ? MENSAJES[falla] : undefined
}

const enlaceEntrar = 'inline-flex min-h-12 items-center justify-center rounded-md bg-acento px-5 font-semibold text-sobre-acento hover:bg-texto hover:text-fondo'

function Resultado({ titulo, children, accion }: { titulo: string; children: ReactNode; accion: string }) {
  const ref = useRef<HTMLHeadingElement>(null)
  useEffect(() => ref.current?.focus(), [])
  return (
    <div className="mx-auto max-w-lg">
      <h1 ref={ref} tabIndex={-1} className="text-3xl font-semibold tracking-tight outline-none sm:text-4xl">
        {titulo}
      </h1>
      <div className="mt-3 space-y-2 text-secundario">{children}</div>
      <Link to="/entrar" className={`mt-8 ${enlaceEntrar}`}>
        {accion}
      </Link>
    </div>
  )
}

export function PaginaInvitacion() {
  const { pathname, search, hash } = useLocation()
  const navegar = useNavigate()
  // El token se quita de la dirección apenas se lee: así no queda en el historial ni en una captura de pantalla.
  const { enlace: guardado, guardarEnlace } = useOutletContext<EnlaceAbierto>()
  const [enlace, setEnlace] = useState(hash || guardado)
  // Con la página ya abierta también puede llegar otro enlace: el completo, pegado después de uno cortado.
  if (hash && hash !== enlace) setEnlace(hash)
  useEffect(() => {
    if (!hash) return
    // Si la persona va a leer la política y vuelve, el enlace sigue abierto.
    guardarEnlace(hash)
    navegar({ pathname, search }, { replace: true })
  }, [hash, pathname, search, navegar, guardarEnlace])
  // Un enlace nuevo empieza de cero, sin lo que quedó del anterior.
  return <Enlace key={enlace} token={tokenDelEnlace(enlace)} alUsarlo={() => guardarEnlace('')} />
}

/** Antes de pedir nada: si el enlace sirve y si la persona tiene que autorizar el uso de sus datos. */
function Enlace({ token, alUsarlo }: { token: string | null; alUsarlo: () => void }) {
  const preparar = useCallback(
    async (_ruta: string, { senal }: OpcionesPedido) => {
      if (!token) return null
      const { pideAutorizacion } = await consultarInvitacion(token, senal)
      return pideAutorizacion ? pedirSinSesion<Privacidad>(rutaPrivacidad(), { senal }) : null
    },
    [token],
  )
  const [preparacion, volverAPreparar] = useConsulta<Privacidad | null>('invitacion', preparar)

  useTitulo('Crea tu contraseña')

  if (!token) {
    return (
      <Resultado titulo="Este enlace no está completo" accion="Ir a iniciar sesión">
        <p>Al enlace de invitación le falta el código que te identifica.</p>
        <p>Ábrelo otra vez desde el mensaje del técnico, completo y tal como llegó. Si ya venció, pídele uno nuevo.</p>
      </Resultado>
    )
  }
  if (preparacion.estado === 'cargando') return <CargaEnPagina texto="Revisando el enlace" />
  if (preparacion.estado === 'error') {
    const deToken = preparacion.error instanceof ErrorApi ? preparacion.error.erroresDe('token')[0] : undefined
    return deToken ? <EnlaceVencido mensaje={deToken} /> : <ErrorEnPagina error={preparacion.error} alReintentar={volverAPreparar} nivel={1} />
  }
  return <CrearContrasena token={token} privacidad={preparacion.datos} alCambiarElAviso={volverAPreparar} alUsarlo={alUsarlo} />
}

const EnlaceVencido = ({ mensaje }: { mensaje: string }) => (
  <Resultado titulo="Este enlace ya no sirve" accion="Ir a iniciar sesión">
    <p>{mensaje}</p>
  </Resultado>
)

interface PropsCrear {
  token: string
  /** El aviso que debe autorizar; null si ya lo hizo o si es el técnico. */
  privacidad: Privacidad | null
  alCambiarElAviso: () => void
  /** La contraseña ya quedó guardada: el enlace no se conserva más. */
  alUsarlo: () => void
}

function CrearContrasena({ token, privacidad, alCambiarElAviso, alUsarlo }: PropsCrear) {
  const [contrasena, setContrasena] = useState('')
  const [tocado, setTocado] = useState(false)
  const [error, setError] = useState<string | undefined>()
  // La que la API no aceptó por llevar el nombre o el correo, que esta página no conoce. Mientras no se cambie, sigue sin servir.
  const [rechazada, setRechazada] = useState<{ contrasena: string; mensaje: string } | null>(null)
  const revisar = (valor: string) => validar(valor) ?? (rechazada?.contrasena === valor ? rechazada.mensaje : undefined)
  const [enviando, setEnviando] = useState(false)
  const [resultado, setResultado] = useState<'guardada' | 'enlace-no-valido' | null>(null)
  const [mensajeEnlace, setMensajeEnlace] = useState<string>('')
  const [falloSistema, setFalloSistema] = useState<'sin-conexion' | 'sistema' | null>(null)
  const refContrasena = useRef<HTMLInputElement>(null)
  const [marcada, setMarcada] = useState(false)
  const [errorCasilla, setErrorCasilla] = useState<string | undefined>()
  const refCasilla = useRef<HTMLInputElement>(null)

  useTitulo(resultado === 'guardada' ? 'Contraseña guardada' : 'Crea tu contraseña')

  if (resultado === 'guardada') {
    return (
      <Resultado titulo="Contraseña guardada" accion="Iniciar sesión">
        <p>Ya puedes iniciar sesión con tu correo y la contraseña que acabas de crear.</p>
      </Resultado>
    )
  }

  if (resultado === 'enlace-no-valido') {
    return <EnlaceVencido mensaje={mensajeEnlace} />
  }

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault()
    if (enviando) return
    const encontrado = validar(contrasena)
    setTocado(true)
    setError(encontrado)
    setFalloSistema(null)
    const faltaCasilla = privacidad !== null && !marcada
    setErrorCasilla(faltaCasilla ? FALTA_CASILLA : undefined)
    if (encontrado) return refContrasena.current?.focus()
    if (faltaCasilla) return refCasilla.current?.focus()

    setEnviando(true)
    try {
      await aceptarInvitacion(token, contrasena, privacidad?.version ?? null)
      alUsarlo()
      setResultado('guardada')
    } catch (problema) {
      setEnviando(false)
      if (problema instanceof ErrorApi) {
        const deToken = problema.erroresDe('token')[0]
        const deContrasena = problema.erroresDe('contrasena')[0]
        if (deToken) {
          setMensajeEnlace(deToken)
          setResultado('enlace-no-valido')
        } else if (deContrasena) {
          setError(deContrasena)
          setRechazada({ contrasena, mensaje: deContrasena })
          refContrasena.current?.focus()
        } else if (problema.erroresDe('acepto')[0] || problema.codigo === 'aviso_cambio') {
          // El aviso cambió, o empezó a pedirse, después de abrir la página: se muestra el que toca.
          alCambiarElAviso()
        } else if (problema.status === 429) {
          setError(`Demasiados intentos seguidos. Espera ${enSegundos(problema.reintentarEnSegundos ?? 60)} y vuelve a intentarlo.`)
        } else {
          setError(problema.detalle ?? 'No se pudo guardar la contraseña. Vuelve a intentarlo.')
        }
      } else {
        setFalloSistema(problema instanceof ErrorSinConexion ? 'sin-conexion' : 'sistema')
      }
    }
  }

  return (
    <div className="mx-auto max-w-lg">
      <TituloPagina>Crea tu contraseña</TituloPagina>
      <p className="mt-3 text-secundario">
        Con ella y tu correo vas a entrar a Vitae Tech. Una frase que recuerdes fácil funciona bien.
      </p>

      {falloSistema && (
        <div className="mt-6">
          <RecuadroArranque
            nivel={2}
            rol="alert"
            titulo={falloSistema === 'sin-conexion' ? 'Sin conexión con el servidor' : 'El sistema tuvo un error'}
            acciones={<BotonArranque alPulsar={() => setFalloSistema(null)}>Entendido</BotonArranque>}
          >
            <p>
              {falloSistema === 'sin-conexion'
                ? 'No hubo respuesta del servidor. Revisa tu conexión y vuelve a intentarlo; el enlace sigue sirviendo.'
                : 'No se pudo guardar la contraseña por una falla del sistema. Vuelve a intentarlo en un momento.'}
            </p>
          </RecuadroArranque>
        </div>
      )}

      <div className="mt-6">
        <TarjetaDeAutorizacion
          alEnviar={(e) => void enviar(e)}
          accion={
            <>
              {privacidad && (
                <CasillaDeAutorizacion
                  ref={refCasilla}
                  privacidad={privacidad}
                  marcada={marcada}
                  alCambiar={(valor) => {
                    setMarcada(valor)
                    setErrorCasilla(undefined)
                  }}
                  error={errorCasilla}
                />
              )}
              <Boton type="submit" ocupado={enviando} textoOcupado="Guardando…" className="w-full">
                Guardar contraseña
              </Boton>
            </>
          }
        >
          <div>
            <CampoContrasena
              ref={refContrasena}
              id="contrasena-nueva"
              etiqueta="Contraseña nueva"
              pista={`Mínimo ${LONGITUD_MINIMA} caracteres. No hacen falta símbolos.`}
              valor={contrasena}
              alCambiar={(v) => {
                setContrasena(v)
                // Con el mínimo ya escrito, dice de una vez por qué no sirve.
                setError(tocado || v.length >= LONGITUD_MINIMA ? revisar(v) : undefined)
              }}
              alSalir={() => {
                if (!contrasena) return
                setTocado(true)
                setError(revisar(contrasena))
              }}
              error={error}
              autoComplete="new-password"
              minLength={LONGITUD_MINIMA}
              maxLength={200}
              required
            />
            <BarraDeFuerza contrasena={contrasena} rechazada={rechazada?.contrasena === contrasena} />
          </div>
          {privacidad && (
            <div className="border-t border-borde/40 pt-5">
              <ResumenDelAviso privacidad={privacidad} />
            </div>
          )}
        </TarjetaDeAutorizacion>
      </div>
      {privacidad && (
        <SiNoAutoriza privacidad={privacidad}>
          No es obligatorio, pero sin tu autorización no puedes usar la aplicación. Cierra esta página: el enlace vence solo. Tu nombre y tu
          correo ya están guardados, y puedes pedir que se borren.
        </SiNoAutoriza>
      )}
    </div>
  )
}
