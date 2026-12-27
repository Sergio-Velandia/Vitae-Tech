import { useNavigate, useParams } from 'react-router'
import { desactivarUsuario, rutaUsuario } from '../../../api/administracion.ts'
import type { UsuarioAdministrado } from '../../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../../arranque/EnPagina.tsx'
import { Aviso } from '../../../componentes/Aviso.tsx'
import { Formulario } from '../../../componentes/Formulario.tsx'
import { useUsuario } from '../../../sesion/contexto.ts'
import { useConsulta } from '../../../utilidades/useConsulta.ts'
import { useFormulario } from '../../../utilidades/useFormulario.ts'
import { EncabezadoDetalle } from '../comun.tsx'
import { rutaDe } from './comun.ts'

export function PaginaDesactivarUsuario() {
  const { usuarioId = '' } = useParams()
  const [consulta, reintentar] = useConsulta<UsuarioAdministrado>(rutaUsuario(usuarioId))
  if (consulta.estado === 'cargando') return <CargaEnPagina texto="Cargando el usuario" />
  if (consulta.estado === 'error') return <ErrorEnPagina error={consulta.error} alReintentar={reintentar} nivel={1} />
  return <DesactivarUsuario usuario={consulta.datos} />
}

function DesactivarUsuario({ usuario }: { usuario: UsuarioAdministrado }) {
  const navegar = useNavigate()
  const yo = useUsuario()
  const formulario = useFormulario({ borrador: null, inicial: {}, validar: () => ({}) })

  async function enviar() {
    const listo = await formulario.enviar(() => desactivarUsuario(usuario.id).then(() => undefined))
    if (listo) navegar(rutaDe(usuario), { state: { aviso: `Desactivaste la cuenta de ${usuario.nombre}. Ya no puede iniciar sesión.` } })
  }

  const razon = usuario.id === yo.id ? 'No puedes desactivar tu propia cuenta.' : !usuario.activo ? 'Esta cuenta ya está inactiva.' : null
  return (
    <>
      <EncabezadoDetalle volver={rutaDe(usuario)} textoVolver={usuario.nombre} titulo="Desactivar cuenta" />
      {razon ? (
        <div className="mt-6 max-w-2xl">
          <Aviso tipo="informacion">{razon}</Aviso>
        </div>
      ) : (
        <>
          <ul className="mt-6 max-w-prose list-disc space-y-1 pl-5">
            <li>{usuario.nombre} no podrá iniciar sesión, y las sesiones que tenga abiertas se cierran.</li>
            <li>No se borra nada: lo que registró queda en la línea de vida de cada equipo.</li>
            <li>Puedes reactivarla cuando quieras.</li>
          </ul>
          <Formulario
            formulario={formulario}
            alEnviar={enviar}
            textoEnviar="Desactivar cuenta"
            variante="delicada"
            textoOcupado="Desactivando…"
            cancelar={rutaDe(usuario)}
          >
            {null}
          </Formulario>
        </>
      )}
    </>
  )
}
