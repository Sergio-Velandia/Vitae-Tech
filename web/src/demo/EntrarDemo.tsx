import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { entrarEnLaDemo, type PerfilDemo } from '../api/cliente.ts'
import { ErrorApi, ErrorSinConexion } from '../api/errores.ts'
import { FalloAlEnviar } from '../arranque/EnPagina.tsx'
import { Aviso } from '../componentes/Aviso.tsx'
import { Boton } from '../componentes/Boton.tsx'
import { EtiquetaDeEjemplo } from '../componentes/EtiquetaDeEjemplo.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { TARJETA } from '../componentes/tarjeta.ts'
import { useSesion } from '../sesion/contexto.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'

const PERFILES: { perfil: PerfilDemo; boton: string; que: string }[] = [
  { perfil: 'tecnico', boton: 'Entrar como técnico', que: 'Registra equipos, atiende servicios por etapas, corrige y traslada. Ve todas las empresas.' },
  { perfil: 'cliente', boton: 'Entrar como cliente', que: 'Consulta los equipos de sus dos empresas, qué se les ha hecho y registra uno nuevo.' },
]

/** La entrada de la demo: se elige con qué papel mirarla, sin cuenta ni contraseña. */
export function PaginaEntrarDemo() {
  useTitulo('Entrar a la demo')
  const { recargarUsuario } = useSesion()
  const [parametros] = useSearchParams()
  const [entrando, setEntrando] = useState<PerfilDemo | null>(null)
  const [mensaje, setMensaje] = useState<string | null>(null)
  const [fallo, setFallo] = useState<'sin-conexion' | 'sistema' | null>(null)
  // En la demo una sesión solo se termina sola porque todo volvió al inicio.
  const reiniciada = parametros.get('motivo') === 'sesion-terminada'

  async function entrar(perfil: PerfilDemo) {
    if (entrando) return
    setEntrando(perfil)
    setMensaje(null)
    setFallo(null)
    try {
      await entrarEnLaDemo(perfil)
      await recargarUsuario()
    } catch (error) {
      setEntrando(null)
      if (error instanceof ErrorApi) setMensaje(error.detalle ?? 'No se pudo entrar a la demo. Vuelve a intentarlo.')
      else setFallo(error instanceof ErrorSinConexion ? 'sin-conexion' : 'sistema')
    }
  }

  return (
    <div className="grid items-center gap-x-20 lg:justify-center lg:grid-cols-[repeat(2,minmax(0,28rem))]">
      <div className="mx-auto w-full max-w-md">
        <TituloPagina>Entrar a la demo</TituloPagina>
        <p className="mt-3 text-secundario">
          Prueba Vitae Tech con empresas y equipos de ejemplo. Elige con qué papel entrar; después puedes cerrar la sesión y probar el otro.
        </p>
        {reiniciada && (
          <div className="mt-6">
            <Aviso tipo="informacion">La demo se reinició: todo volvió a los datos de ejemplo y tu sesión se cerró. Vuelve a entrar para seguir probando.</Aviso>
          </div>
        )}
        <div className="mt-6 empty:hidden">
          <FalloAlEnviar fallo={fallo} alCerrar={() => setFallo(null)} />
        </div>
        <ul className="mt-6 space-y-4">
          {PERFILES.map(({ perfil, boton, que }) => (
            <li key={perfil} className={`p-4 sm:p-5 ${TARJETA}`}>
              <p id={`que-${perfil}`}>{que}</p>
              <Boton
                variante={perfil === 'tecnico' ? 'principal' : 'secundario'}
                aria-describedby={`que-${perfil}`}
                ocupado={entrando === perfil}
                textoOcupado="Entrando…"
                onClick={() => void entrar(perfil)}
                className="mt-4 w-full"
              >
                {boton}
              </Boton>
            </li>
          ))}
        </ul>
        <div className="mt-4">
          <Aviso>{mensaje}</Aviso>
        </div>
      </div>
      {/* La etiqueta (capa A) no comparte pantalla con el recuadro del sistema (capa C). */}
      {!fallo && <EtiquetaDeEjemplo />}
    </div>
  )
}
