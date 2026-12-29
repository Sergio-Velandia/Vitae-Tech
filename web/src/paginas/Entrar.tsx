import { useRef, useState, type FormEvent } from 'react'
import { useSearchParams } from 'react-router'
import { ErrorApi, ErrorSinConexion } from '../api/errores.ts'
import { BotonArranque, RecuadroArranque } from '../arranque/RecuadroArranque.tsx'
import { Aviso } from '../componentes/Aviso.tsx'
import { Boton } from '../componentes/Boton.tsx'
import { Campo, CampoContrasena } from '../componentes/Campo.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { useSesion } from '../sesion/contexto.ts'
import { codigoDeEquipo, destinoSeguro } from '../sesion/volver.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'
import { enSegundos } from '../utilidades/formato.ts'

interface ErroresEntrar {
  correo?: string
  contrasena?: string
}

const FORMATO_CORREO = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

function validar(correo: string, contrasena: string): ErroresEntrar {
  const errores: ErroresEntrar = {}
  if (!correo.trim()) errores.correo = 'Escribe tu correo.'
  else if (!FORMATO_CORREO.test(correo.trim())) errores.correo = 'Ese correo no está completo. Escríbelo como nombre@empresa.com.'
  if (!contrasena) errores.contrasena = 'Escribe tu contraseña.'
  return errores
}

function mensajeDeError(error: ErrorApi): string {
  if (error.status === 429) {
    const espera = error.reintentarEnSegundos
    return espera
      ? `Demasiados intentos seguidos. Espera ${enSegundos(espera)} y vuelve a intentarlo.`
      : 'Demasiados intentos seguidos. Espera un minuto y vuelve a intentarlo.'
  }
  if (error.status === 401) return error.detalle ?? 'El correo o la contraseña no son correctos.'
  return error.detalle ?? 'No se pudo iniciar sesión. Revisa los datos y vuelve a intentarlo.'
}

export function PaginaEntrar() {
  useTitulo('Iniciar sesión')
  const { entrar } = useSesion()
  const [parametros] = useSearchParams()
  const destino = destinoSeguro(parametros.get('volver'))
  const codigo = codigoDeEquipo(destino)
  const sesionTerminada = parametros.get('motivo') === 'sesion-terminada'

  const [correo, setCorreo] = useState('')
  const [contrasena, setContrasena] = useState('')
  const [tocados, setTocados] = useState<{ correo?: boolean; contrasena?: boolean }>({})
  const [errores, setErrores] = useState<ErroresEntrar>({})
  const [mensaje, setMensaje] = useState<string | null>(null)
  const [falloSistema, setFalloSistema] = useState<'sin-conexion' | 'sistema' | null>(null)
  const [enviando, setEnviando] = useState(false)
  const refCorreo = useRef<HTMLInputElement>(null)
  const refContrasena = useRef<HTMLInputElement>(null)

  function revisarCampo(campo: keyof ErroresEntrar) {
    setTocados((t) => ({ ...t, [campo]: true }))
    setErrores((e) => ({ ...e, [campo]: validar(correo, contrasena)[campo] }))
  }

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault()
    if (enviando) return
    const encontrados = validar(correo, contrasena)
    setTocados({ correo: true, contrasena: true })
    setErrores(encontrados)
    setMensaje(null)
    setFalloSistema(null)
    if (encontrados.correo) return refCorreo.current?.focus()
    if (encontrados.contrasena) return refContrasena.current?.focus()

    setEnviando(true)
    try {
      await entrar(correo.trim(), contrasena)
    } catch (error) {
      setEnviando(false)
      if (error instanceof ErrorApi) {
        const deCorreo = error.erroresDe('correo')[0]
        const deContrasena = error.erroresDe('contrasena')[0]
        if (deCorreo || deContrasena) {
          setErrores({ correo: deCorreo, contrasena: deContrasena })
          ;(deCorreo ? refCorreo : refContrasena).current?.focus()
        } else {
          setMensaje(mensajeDeError(error))
        }
      } else {
        setFalloSistema(error instanceof ErrorSinConexion ? 'sin-conexion' : 'sistema')
      }
    }
  }

  return (
    <div className="grid items-center gap-x-20 lg:justify-center lg:grid-cols-[repeat(2,minmax(0,28rem))]">
      <div className="mx-auto w-full max-w-md">
        <TituloPagina>Iniciar sesión</TituloPagina>
        <p className="mt-3 text-secundario">
          {codigo ? (
            <>
              Inicia sesión para ver el equipo <span className="font-mono text-texto">{codigo}</span>.
            </>
          ) : (
            'Entra con el correo y la contraseña de tu cuenta de Vitae Tech.'
          )}
        </p>

        {sesionTerminada && (
          <div className="mt-6">
            <Aviso tipo="informacion">Tu sesión terminó. Inicia sesión de nuevo para seguir donde ibas.</Aviso>
          </div>
        )}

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
                  ? 'No hubo respuesta del servidor. Revisa tu conexión y vuelve a intentarlo; lo que escribiste sigue ahí.'
                  : 'No se pudo iniciar sesión por una falla del sistema. Vuelve a intentarlo en un momento.'}
              </p>
            </RecuadroArranque>
          </div>
        )}

        <form noValidate onSubmit={(e) => void enviar(e)} className="mt-8 space-y-5">
          <Campo
            ref={refCorreo}
            id="correo"
            etiqueta="Correo"
            tipo="email"
            valor={correo}
            alCambiar={(v) => {
              setCorreo(v)
              if (tocados.correo) setErrores((e) => ({ ...e, correo: validar(v, contrasena).correo }))
            }}
            alSalir={() => revisarCampo('correo')}
            error={errores.correo}
            autoComplete="username"
            inputMode="email"
            spellCheck={false}
            autoCapitalize="none"
            autoCorrect="off"
            placeholder="nombre@empresa.com"
            required
          />
          <CampoContrasena
            ref={refContrasena}
            id="contrasena"
            etiqueta="Contraseña"
            valor={contrasena}
            alCambiar={(v) => {
              setContrasena(v)
              if (tocados.contrasena) setErrores((e) => ({ ...e, contrasena: validar(correo, v).contrasena }))
            }}
            alSalir={() => revisarCampo('contrasena')}
            error={errores.contrasena}
            autoComplete="current-password"
            required
          />
          <Aviso>{mensaje}</Aviso>
          <Boton type="submit" ocupado={enviando} textoOcupado="Iniciando sesión…" className="w-full sm:w-auto">
            Iniciar sesión
          </Boton>
        </form>

        <p className="mt-10 text-sm text-secundario">
          ¿Olvidaste tu contraseña o todavía no tienes una? Pídele al técnico un enlace para crearla.
        </p>
      </div>
      {/* La etiqueta (capa A) no comparte pantalla con el recuadro del sistema (capa C). */}
      {!falloSistema && <EtiquetaDeEjemplo />}
    </div>
  )
}

/** Qué es Vitae Tech, sin explicarlo: la etiqueta que va pegada en cada equipo. Solo donde hay espacio de sobra. */
function EtiquetaDeEjemplo() {
  return (
    <figure className="hidden max-w-md lg:block">
      <img src="/etiqueta-ejemplo.svg" alt="" width={600} height={300} loading="lazy" className="h-auto w-full" />
      <figcaption className="mt-5 text-secundario">
        Cada equipo lleva su etiqueta. Escanéala con el celular para abrir su ficha y todo lo que se le ha hecho.
      </figcaption>
    </figure>
  )
}
