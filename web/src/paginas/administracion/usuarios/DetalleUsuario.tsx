// Una cuenta: su enlace de invitación, sus empresas, sus datos y desactivarla o reactivarla.
import { useState } from 'react'
import { useParams } from 'react-router'
import { actualizarUsuario, rutaUsuario } from '../../../api/administracion.ts'
import { pedir } from '../../../api/cliente.ts'
import { ErrorApi } from '../../../api/errores.ts'
import type { Empresa, UsuarioAdministrado } from '../../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../../arranque/EnPagina.tsx'
import { Aviso } from '../../../componentes/Aviso.tsx'
import { Boton, EnlaceBoton } from '../../../componentes/Boton.tsx'
import { Campo } from '../../../componentes/Campo.tsx'
import { Columnas } from '../../../componentes/Columnas.tsx'
import { Formulario } from '../../../componentes/Formulario.tsx'
import { useUsuario } from '../../../sesion/contexto.ts'
import { fecha } from '../../../utilidades/formato.ts'
import { useFormulario } from '../../../utilidades/useFormulario.ts'
import type { Visto } from '../../../utilidades/vigencia.ts'
import { EncabezadoDetalle, Seccion } from '../comun.tsx'
import { estadoDeCuenta, LISTA, mensajeDeFallo, rolDe, rutaDe, useUsuariosYEmpresas, validarDatos } from './comun.ts'
import { AutorizacionDeDatos } from './AutorizacionDeDatos.tsx'
import { Invitar } from './Invitar.tsx'
import { Membresias } from './Membresias.tsx'

export function PaginaUsuario() {
  const { usuarioId = '' } = useParams()
  const consulta = useUsuariosYEmpresas<UsuarioAdministrado>(rutaUsuario(usuarioId))
  if (consulta.estado === 'cargando') return <CargaEnPagina texto="Cargando el usuario" />
  if (consulta.estado === 'error') return <ErrorEnPagina error={consulta.error} alReintentar={consulta.reintentar} nivel={1} />
  if (consulta.datos.datosBorradosEn) return <CuentaBorrada usuario={consulta.datos} borradaEn={consulta.datos.datosBorradosEn} />
  return <DetalleUsuario key={consulta.datos.id} inicial={consulta.datos} empresas={consulta.empresas} />
}

/** No se edita, no se invita y no recibe empresas: solo queda la prueba de que autorizó. */
function CuentaBorrada({ usuario, borradaEn }: { usuario: UsuarioAdministrado; borradaEn: string }) {
  return (
    <>
      <EncabezadoDetalle volver={LISTA} textoVolver="Usuarios" titulo={usuario.nombre}>
        Sus datos se borraron el {fecha(borradaEn)}. Esta cuenta no se puede editar, invitar ni reactivar. Lo que registró sigue en el historial.
      </EncabezadoDetalle>
      <Seccion titulo="Autorización de datos">
        <AutorizacionDeDatos autorizaciones={usuario.autorizaciones} borrada />
      </Seccion>
    </>
  )
}

function DetalleUsuario({ inicial, empresas }: { inicial: UsuarioAdministrado; empresas: Empresa[] }) {
  // Se actualiza en la página, sin volver a pedirlo: así un enlace de invitación recién generado no desaparece.
  const [usuario, setUsuario] = useState(inicial)
  // Cada guardado propio empieza el formulario otra vez, con la versión nueva.
  const [guardados, setGuardados] = useState(0)
  const [aviso, setAviso] = useState<string | null>(null)
  const yo = useUsuario()
  const esCliente = usuario.rol === 'cliente'
  const activas = new Set(empresas.filter((e) => e.activa).map((e) => e.id))
  const conEmpresaActiva = usuario.empresaIds.some((id) => activas.has(id))

  function alGuardar(nuevo: UsuarioAdministrado, texto: string | null) {
    setUsuario(nuevo)
    setGuardados((n) => n + 1)
    setAviso(texto)
  }

  /** Si alguien cambió la cuenta entre tanto: la página se actualiza sin cerrar el formulario. */
  async function recargar(): Promise<UsuarioAdministrado> {
    const nuevo = await pedir<UsuarioAdministrado>(rutaUsuario(usuario.id))
    setUsuario(nuevo)
    return nuevo
  }

  return (
    <>
      <EncabezadoDetalle volver={LISTA} textoVolver="Usuarios" titulo={usuario.nombre}>
        <span className="block break-all text-texto">{usuario.correo}</span>
        {rolDe(usuario)}. {estadoDeCuenta(usuario)}.
      </EncabezadoDetalle>

      {usuario.activo && (
        <Seccion titulo="Enlace de invitación">
          <Invitar
            usuario={usuario}
            impedimento={esCliente && !conEmpresaActiva ? 'Asígnale al menos una empresa activa antes de invitarlo: sin empresa no vería ningún equipo.' : null}
          />
        </Seccion>
      )}
      {esCliente && (
        <Seccion titulo="Empresas">
          <Membresias usuario={usuario} empresas={empresas} alCambiar={(empresaIds) => setUsuario((u) => ({ ...u, empresaIds }))} />
        </Seccion>
      )}
      <Seccion titulo="Datos de la cuenta">
        <EditarDatos
          key={guardados}
          usuario={usuario}
          alEnviar={() => setAviso(null)}
          alGuardar={(nuevo) => alGuardar(nuevo, 'Guardaste los cambios de la cuenta.')}
          recargar={recargar}
        />
        <Aviso tipo="informacion">{aviso}</Aviso>
      </Seccion>
      {esCliente && (
        <Seccion titulo="Autorización de datos">
          <AutorizacionDeDatos autorizaciones={usuario.autorizaciones} />
        </Seccion>
      )}
      {usuario.id !== yo.id && (
        <Seccion titulo={usuario.activo ? 'Desactivar' : 'Reactivar'}>
          {usuario.activo ? (
            <>
              <p className="text-secundario">Si ya no debe entrar. Se cierran sus sesiones y no se borra nada.</p>
              <EnlaceBoton variante="delicada" a={`${rutaDe(usuario)}/desactivar`} className="mt-3">
                Desactivar cuenta
              </EnlaceBoton>
            </>
          ) : (
            <Reactivar usuario={usuario} alReactivar={(nuevo) => alGuardar(nuevo, null)} recargar={recargar} />
          )}
        </Seccion>
      )}
      {esCliente && (
        <Seccion titulo="Borrar sus datos">
          <p className="text-secundario">Si esta persona te lo pidió. Primero se registra la solicitud; todavía no se borra nada.</p>
          <EnlaceBoton variante="secundario" a={`/administracion/borrados/nueva?cuenta=${usuario.id}`} className="mt-3">
            Registrar su solicitud
          </EnlaceBoton>
        </Seccion>
      )}
    </>
  )
}

const contextoDe = (usuario: UsuarioAdministrado): Visto => ({ cuenta: { nombre: 'Estado de la cuenta', valor: estadoDeCuenta(usuario) } })

const describir = (v: { nombre: string; correo: string }): Visto => ({
  nombre: { nombre: 'Nombre completo', valor: v.nombre.trim() },
  correo: { nombre: 'Correo', valor: v.correo.trim() },
})

interface PropsEditar {
  usuario: UsuarioAdministrado
  alEnviar: () => void
  alGuardar: (usuario: UsuarioAdministrado) => void
  recargar: () => Promise<UsuarioAdministrado>
}

function EditarDatos({ usuario, alEnviar, alGuardar, recargar }: PropsEditar) {
  const formulario = useFormulario({
    borrador: `usuario:${usuario.id}`,
    inicial: { nombre: usuario.nombre, correo: usuario.correo },
    validar: validarDatos,
    vigencia: {
      version: usuario.version,
      contexto: contextoDe(usuario),
      describir,
      recargar: async () => {
        const nuevo = await recargar()
        return { version: nuevo.version, inicial: { nombre: nuevo.nombre, correo: nuevo.correo }, contexto: contextoDe(nuevo) }
      },
    },
  })

  async function enviar() {
    alEnviar()
    let nuevo: UsuarioAdministrado | null = null
    const listo = await formulario.enviar(async (v, version) => {
      nuevo = await actualizarUsuario(usuario.id, { nombre: v.nombre.trim(), correo: v.correo.trim(), activo: usuario.activo, version })
    })
    if (listo && nuevo) alGuardar(nuevo)
  }

  return (
    <Formulario formulario={formulario} alEnviar={enviar} textoEnviar="Guardar cambios" textoOcupado="Guardando…" cancelar={LISTA}>
      <Columnas>
        <Campo {...formulario.campo('nombre')} etiqueta="Nombre completo" maxLength={200} autoComplete="off" />
        <Campo
          {...formulario.campo('correo')}
          etiqueta="Correo"
          pista="Con este correo inicia sesión."
          tipo="email"
          maxLength={254}
          autoComplete="off"
          spellCheck={false}
        />
      </Columnas>
    </Formulario>
  )
}

interface PropsReactivar {
  usuario: UsuarioAdministrado
  alReactivar: (usuario: UsuarioAdministrado) => void
  recargar: () => Promise<unknown>
}

function Reactivar({ usuario, alReactivar, recargar }: PropsReactivar) {
  const [ocupado, setOcupado] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function reactivar() {
    setOcupado(true)
    setError(null)
    try {
      const { id, nombre, correo, version } = usuario
      alReactivar(await actualizarUsuario(id, { nombre, correo, activo: true, version }))
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 409) {
        // Se muestran sus datos nuevos y se decide otra vez, ya sabiendo qué cambió.
        await recargar().catch(() => undefined)
        setError('La cuenta cambió entre tanto y no se reactivó. Revisa sus datos y vuelve a intentarlo.')
      } else setError(mensajeDeFallo(fallo, 'reactivó la cuenta'))
      setOcupado(false)
    }
  }

  return (
    <>
      <p className="text-secundario">Podrá volver a iniciar sesión con su contraseña, o con un enlace de invitación nuevo.</p>
      <Boton variante="secundario" className="mt-3" ocupado={ocupado} textoOcupado="Reactivando…" onClick={() => void reactivar()}>
        Reactivar cuenta
      </Boton>
      <Aviso>{error}</Aviso>
    </>
  )
}
