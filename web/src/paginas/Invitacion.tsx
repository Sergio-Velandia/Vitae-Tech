import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { Link, useLocation, useNavigate } from 'react-router'
import { aceptarInvitacion } from '../api/cliente.ts'
import { ErrorApi, ErrorSinConexion } from '../api/errores.ts'
import { BotonArranque, RecuadroArranque } from '../arranque/RecuadroArranque.tsx'
import { Boton } from '../componentes/Boton.tsx'
import { CampoContrasena } from '../componentes/Campo.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { useTitulo } from '../utilidades/useTitulo.ts'
import { LONGITUD_MINIMA, tokenDelEnlace } from './invitacion.ts'
import { enSegundos } from '../utilidades/formato.ts'


function validar(contrasena: string): string | undefined {
  if (!contrasena) return `Escribe una contraseña de al menos ${LONGITUD_MINIMA} caracteres.`
  const faltan = LONGITUD_MINIMA - contrasena.length
  if (faltan > 0) return `Te ${faltan === 1 ? 'falta 1 carácter' : `faltan ${faltan} caracteres`}: la contraseña debe tener al menos ${LONGITUD_MINIMA}.`
  return undefined
}

const enlaceEntrar = 'inline-flex min-h-12 items-center justify-center rounded-md bg-acento px-5 font-semibold text-sobre-acento hover:bg-texto hover:text-fondo'

function Resultado({ titulo, children, accion }: { titulo: string; children: ReactNode; accion: string }) {
  const ref = useRef<HTMLHeadingElement>(null)
  useEffect(() => ref.current?.focus(), [])
  return (
    <div>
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
  const [enlace, setEnlace] = useState(hash)
  // Con la página ya abierta también puede llegar otro enlace: el completo, pegado después de uno cortado.
  if (hash && hash !== enlace) setEnlace(hash)
  useEffect(() => {
    if (hash) navegar({ pathname, search }, { replace: true })
  }, [hash, pathname, search, navegar])
  // Un enlace nuevo empieza de cero, sin lo que quedó del anterior.
  return <CrearContrasena key={enlace} token={tokenDelEnlace(enlace)} />
}

function CrearContrasena({ token }: { token: string | null }) {
  const [contrasena, setContrasena] = useState('')
  const [tocado, setTocado] = useState(false)
  const [error, setError] = useState<string | undefined>()
  const [enviando, setEnviando] = useState(false)
  const [resultado, setResultado] = useState<'guardada' | 'enlace-no-valido' | null>(null)
  const [mensajeEnlace, setMensajeEnlace] = useState<string>('')
  const [falloSistema, setFalloSistema] = useState<'sin-conexion' | 'sistema' | null>(null)
  const refContrasena = useRef<HTMLInputElement>(null)

  useTitulo(resultado === 'guardada' ? 'Contraseña guardada' : 'Crea tu contraseña')

  if (!token) {
    return (
      <Resultado titulo="Este enlace no está completo" accion="Ir a iniciar sesión">
        <p>Al enlace de invitación le falta el código que te identifica.</p>
        <p>Ábrelo otra vez desde el mensaje del técnico, completo y tal como llegó. Si ya venció, pídele uno nuevo.</p>
      </Resultado>
    )
  }

  if (resultado === 'guardada') {
    return (
      <Resultado titulo="Contraseña guardada" accion="Iniciar sesión">
        <p>Ya puedes iniciar sesión con tu correo y la contraseña que acabas de crear.</p>
      </Resultado>
    )
  }

  if (resultado === 'enlace-no-valido') {
    return (
      <Resultado titulo="Este enlace ya no sirve" accion="Ir a iniciar sesión">
        <p>{mensajeEnlace}</p>
      </Resultado>
    )
  }

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault()
    if (enviando || !token) return
    const encontrado = validar(contrasena)
    setTocado(true)
    setError(encontrado)
    setFalloSistema(null)
    if (encontrado) return refContrasena.current?.focus()

    setEnviando(true)
    try {
      await aceptarInvitacion(token, contrasena)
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
          refContrasena.current?.focus()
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
    <>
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

      <form noValidate onSubmit={(e) => void enviar(e)} className="mt-8 space-y-5">
        <CampoContrasena
          ref={refContrasena}
          id="contrasena-nueva"
          etiqueta="Contraseña nueva"
          pista={`Mínimo ${LONGITUD_MINIMA} caracteres.`}
          valor={contrasena}
          alCambiar={(v) => {
            setContrasena(v)
            if (tocado) setError(validar(v))
          }}
          alSalir={() => {
            setTocado(true)
            setError(validar(contrasena))
          }}
          error={error}
          autoComplete="new-password"
          minLength={LONGITUD_MINIMA}
          maxLength={200}
          required
        />
        <Boton type="submit" ocupado={enviando} textoOcupado="Guardando…" className="w-full sm:w-auto">
          Guardar contraseña
        </Boton>
      </form>
    </>
  )
}
