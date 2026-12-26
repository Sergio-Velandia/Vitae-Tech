// Usuarios: lista, crear clientes, editar, membresías, enlace de invitación, desactivar y reactivar.
// La app solo crea clientes y nunca pone contraseñas: cada persona define la suya con el enlace de invitación, que se
// muestra una sola vez y vive solo en la memoria de esta página (nunca en el borrador ni en el almacenamiento).
import { Copy, Plus } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import {
  actualizarUsuario,
  asignarEmpresa,
  crearCliente,
  desactivarUsuario,
  generarInvitacion,
  quitarEmpresa,
  rutaEmpresas,
  rutaUsuario,
  rutaUsuarios,
} from '../../api/administracion.ts'
import { pedir } from '../../api/cliente.ts'
import { ErrorApi, ErrorSinConexion, SesionTerminada } from '../../api/errores.ts'
import type { Empresa, Invitacion, ListaPaginada, UsuarioAdministrado } from '../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { Aviso } from '../../componentes/Aviso.tsx'
import { EstadoVacio } from '../../componentes/EstadoVacio.tsx'
import { Boton, EnlaceBoton } from '../../componentes/Boton.tsx'
import { Campo, CLASES_INPUT } from '../../componentes/Campo.tsx'
import { Seleccion } from '../../componentes/Controles.tsx'
import { Formulario } from '../../componentes/Formulario.tsx'
import { TARJETA } from '../../componentes/tarjeta.ts'
import { useUsuario } from '../../sesion/contexto.ts'
import { fechaHora } from '../../utilidades/formato.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { useFormulario } from '../../utilidades/useFormulario.ts'
import type { Visto } from '../../utilidades/vigencia.ts'
import { EncabezadoAdministracion, EncabezadoDetalle, Seccion } from './comun.tsx'

const LISTA = '/administracion/usuarios'
const rutaDe = (usuario: Pick<UsuarioAdministrado, 'id'>) => `${LISTA}/${usuario.id}`

/** El estado de una cuenta, en palabras. */
function estadoDeCuenta(usuario: UsuarioAdministrado): string {
  if (!usuario.activo) return 'Inactiva: no puede iniciar sesión'
  if (!usuario.tieneContrasena) return 'Sin contraseña: falta el enlace de invitación'
  return 'Activa'
}

const rolDe = (usuario: UsuarioAdministrado) => (usuario.rol === 'admin' ? 'Técnico' : 'Cliente')

/** Un mensaje para una acción que falló, sin repetir lo que ya maneja la sesión. */
function mensajeDeFallo(fallo: unknown, que: string): string | null {
  if (fallo instanceof SesionTerminada) return null
  if (fallo instanceof ErrorApi) return fallo.detalle ?? fallo.titulo
  if (fallo instanceof ErrorSinConexion) return `No se ${que}: no hubo respuesta del servidor. Revisa tu conexión y vuelve a intentarlo.`
  return `No se ${que} por una falla del sistema. Vuelve a intentarlo en un momento.`
}

/** Usuarios y empresas a la vez: la lista y el detalle nombran las empresas de cada cliente. */
function useUsuariosYEmpresas<T>(rutaPrincipal: string) {
  const [principal, reintentarPrincipal] = useConsulta<T>(rutaPrincipal)
  const [empresas, reintentarEmpresas] = useConsulta<ListaPaginada<Empresa>>(rutaEmpresas())
  const reintentar = () => {
    reintentarPrincipal()
    reintentarEmpresas()
  }
  if (principal.estado === 'error') return { estado: 'error' as const, error: principal.error, reintentar }
  if (empresas.estado === 'error') return { estado: 'error' as const, error: empresas.error, reintentar }
  if (principal.estado === 'cargando' || empresas.estado === 'cargando') return { estado: 'cargando' as const }
  return { estado: 'lista' as const, datos: principal.datos, empresas: empresas.datos.elementos }
}

export function PaginaUsuarios() {
  const consulta = useUsuariosYEmpresas<ListaPaginada<UsuarioAdministrado>>(rutaUsuarios())
  return (
    <>
      <EncabezadoAdministracion
        titulo="Usuarios"
        accion={
          <EnlaceBoton a={`${LISTA}/nuevo`}>
            <Plus aria-hidden className="size-5" />
            Crear cliente
          </EnlaceBoton>
        }
      >
        Las cuentas de tus clientes. Cada cliente ve solo los equipos de sus empresas y define su contraseña con un
        enlace de invitación.
      </EncabezadoAdministracion>
      <div className="mt-6">
        {consulta.estado === 'cargando' && <CargaEnPagina texto="Cargando usuarios" />}
        {consulta.estado === 'error' && <ErrorEnPagina error={consulta.error} alReintentar={consulta.reintentar} />}
        {consulta.estado === 'lista' && <ListaUsuarios lista={consulta.datos} empresas={consulta.empresas} />}
      </div>
    </>
  )
}

function ListaUsuarios({ lista, empresas }: { lista: ListaPaginada<UsuarioAdministrado>; empresas: Empresa[] }) {
  const nombres = new Map(empresas.map((e) => [e.id, e.nombre]))
  if (lista.total === 0) {
    return (
      <EstadoVacio titulo="Todavía no hay usuarios">
        <p>Crea la cuenta de un cliente para que consulte los equipos de su empresa.</p>
      </EstadoVacio>
    )
  }
  return (
    <>
      <p className="text-secundario">
        {lista.total === 1 ? '1 usuario' : `${lista.total} usuarios`}
        {lista.total > lista.elementos.length && `; se muestran los primeros ${lista.elementos.length}`}.
      </p>
      <ul className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        {lista.elementos.map((usuario) => (
          <li key={usuario.id}>
            <Link to={rutaDe(usuario)} className={`flex h-full flex-col gap-1 p-4 hover:border-texto ${TARJETA}`}>
              <span className="text-lg font-semibold">{usuario.nombre}</span>
              <span className="text-sm break-all text-secundario">{usuario.correo}</span>
              <span className="text-sm text-secundario">
                {rolDe(usuario)}. {estadoDeCuenta(usuario)}.
              </span>
              {usuario.rol === 'cliente' && (
                <span className="text-sm text-secundario">
                  {usuario.empresaIds.length === 0
                    ? 'Sin empresa asignada.'
                    : usuario.empresaIds.map((id) => nombres.get(id) ?? 'Empresa desconocida').join(', ')}
                </span>
              )}
            </Link>
          </li>
        ))}
      </ul>
    </>
  )
}

const CORREO = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

function validarDatos(v: { nombre: string; correo: string }) {
  const nombre = v.nombre.trim()
  const correo = v.correo.trim()
  return {
    nombre: !nombre ? 'Escribe el nombre completo.' : nombre.length < 2 || nombre.length > 200 ? 'Debe tener entre 2 y 200 caracteres.' : undefined,
    correo: !correo
      ? 'Escribe el correo con el que va a iniciar sesión.'
      : !CORREO.test(correo) || correo.length > 254
        ? 'Escribe un correo completo, como nombre@empresa.com.'
        : undefined,
  }
}

/** Casillas para elegir varias empresas. No van al borrador: son pocas y se ven de un vistazo. */
function Casillas({ empresas, elegidas, alCambiar }: { empresas: Empresa[]; elegidas: string[]; alCambiar: (ids: string[]) => void }) {
  return (
    <fieldset>
      <legend className="font-semibold">
        Empresas <span className="font-normal text-secundario">(opcional)</span>
      </legend>
      <p id="empresas-pista" className="text-sm text-secundario">
        Las que puede consultar. Sin al menos una activa no podrás enviarle el enlace de invitación.
      </p>
      {empresas.length === 0 ? (
        <p className="mt-2 text-secundario">No hay empresas activas. Crea una primero.</p>
      ) : (
        <div className="mt-2 grid gap-2">
          {empresas.map((empresa) => (
            <label key={empresa.id} className="flex min-h-11 cursor-pointer items-center gap-3 rounded-md border border-borde bg-panel px-3 has-checked:border-acento">
              <input
                type="checkbox"
                className="size-5 accent-acento"
                checked={elegidas.includes(empresa.id)}
                aria-describedby="empresas-pista"
                onChange={(evento) =>
                  alCambiar(evento.target.checked ? [...elegidas, empresa.id] : elegidas.filter((id) => id !== empresa.id))
                }
              />
              {empresa.nombre}
            </label>
          ))}
        </div>
      )}
    </fieldset>
  )
}

export function PaginaNuevoUsuario() {
  const [consulta, reintentar] = useConsulta<ListaPaginada<Empresa>>(rutaEmpresas())
  return (
    <>
      <EncabezadoDetalle volver={LISTA} textoVolver="Usuarios" titulo="Crear cliente">
        La cuenta se crea sin contraseña. Después genera su enlace de invitación para que la defina.
      </EncabezadoDetalle>
      {consulta.estado === 'cargando' && (
        <div className="mt-6">
          <CargaEnPagina texto="Cargando empresas" />
        </div>
      )}
      {consulta.estado === 'error' && (
        <div className="mt-6">
          <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
        </div>
      )}
      {consulta.estado === 'lista' && <FormularioNuevoCliente empresas={consulta.datos.elementos.filter((e) => e.activa)} />}
    </>
  )
}

function FormularioNuevoCliente({ empresas }: { empresas: Empresa[] }) {
  const navegar = useNavigate()
  const [elegidas, setElegidas] = useState<string[]>([])
  const formulario = useFormulario({ borrador: 'nuevo-cliente', inicial: { nombre: '', correo: '' }, validar: validarDatos })

  async function enviar() {
    let creado: UsuarioAdministrado | null = null
    const listo = await formulario.enviar(async (v) => {
      creado = await crearCliente(v.nombre.trim(), v.correo.trim())
    })
    if (!listo || !creado) return
    const usuario: UsuarioAdministrado = creado
    // La cuenta ya existe: si alguna empresa no se asigna, se dice en su página para asignarla desde ahí.
    const sinAsignar: string[] = []
    for (const id of elegidas) {
      try {
        await asignarEmpresa(usuario.id, id)
      } catch {
        sinAsignar.push(empresas.find((e) => e.id === id)?.nombre ?? id)
      }
    }
    const aviso =
      sinAsignar.length > 0
        ? `Creaste la cuenta de ${usuario.nombre}, pero no se asignó ${sinAsignar.join(', ')}. Asígnala aquí abajo.`
        : `Creaste la cuenta de ${usuario.nombre}. Ahora genera su enlace de invitación para que defina su contraseña.`
    navegar(rutaDe(usuario), { state: { aviso } })
  }

  return (
    <Formulario formulario={formulario} alEnviar={enviar} textoEnviar="Crear cliente" textoOcupado="Creando…" cancelar={LISTA}>
      <Campo {...formulario.campo('nombre')} etiqueta="Nombre completo" maxLength={200} autoComplete="off" />
      <Campo
        {...formulario.campo('correo')}
        etiqueta="Correo"
        pista="Con este correo inicia sesión. No se le envía nada: el enlace se lo compartes tú."
        tipo="email"
        maxLength={254}
        autoComplete="off"
        spellCheck={false}
      />
      <Casillas empresas={empresas} elegidas={elegidas} alCambiar={setElegidas} />
    </Formulario>
  )
}

export function PaginaUsuario() {
  const { usuarioId = '' } = useParams()
  const consulta = useUsuariosYEmpresas<UsuarioAdministrado>(rutaUsuario(usuarioId))
  if (consulta.estado === 'cargando') return <CargaEnPagina texto="Cargando el usuario" />
  if (consulta.estado === 'error') return <ErrorEnPagina error={consulta.error} alReintentar={consulta.reintentar} nivel={1} />
  return <DetalleUsuario key={consulta.datos.id} inicial={consulta.datos} empresas={consulta.empresas} />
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
    </>
  )
}

function Invitar({ usuario, impedimento }: { usuario: UsuarioAdministrado; impedimento: string | null }) {
  const [invitacion, setInvitacion] = useState<Invitacion | null>(null)
  const [generando, setGenerando] = useState(false)
  const [copiado, setCopiado] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function generar() {
    setGenerando(true)
    setError(null)
    setCopiado(false)
    try {
      setInvitacion(await generarInvitacion(usuario.id))
    } catch (fallo) {
      setError(mensajeDeFallo(fallo, 'generó el enlace'))
    } finally {
      setGenerando(false)
    }
  }

  async function copiar() {
    if (!invitacion) return
    try {
      await navigator.clipboard.writeText(invitacion.enlace)
      setCopiado(true)
    } catch {
      // Sin permiso para el portapapeles: se selecciona el enlace para copiarlo a mano.
      const campo = document.getElementById('enlace-invitacion') as HTMLInputElement | null
      campo?.select()
      setError('No se pudo copiar solo. El enlace quedó seleccionado: cópialo con el menú o con Ctrl+C.')
    }
  }

  return (
    <>
      <p className="text-secundario">
        {usuario.tieneContrasena
          ? 'Ya tiene contraseña. Si la olvidó, genera un enlace para que defina una nueva.'
          : 'Genera el enlace y compártelo por el medio que uses con tu cliente. Con él define su contraseña.'}{' '}
        Sirve una sola vez; generar otro anula el anterior.
      </p>
      {impedimento ? (
        <div className="mt-3">
          <Aviso tipo="informacion">{impedimento}</Aviso>
        </div>
      ) : (
        <Boton variante={invitacion ? 'secundario' : 'principal'} className="mt-3" ocupado={generando} textoOcupado="Generando…" onClick={() => void generar()}>
          {invitacion ? 'Generar otro enlace' : 'Generar enlace de invitación'}
        </Boton>
      )}
      {invitacion && (
        <div className="mt-4 rounded-md border border-acento bg-panel p-4">
          <label htmlFor="enlace-invitacion" className="font-semibold">
            Enlace para {usuario.nombre}
          </label>
          <input
            id="enlace-invitacion"
            readOnly
            value={invitacion.enlace}
            onFocus={(evento) => evento.target.select()}
            aria-describedby="enlace-vence"
            className={`${CLASES_INPUT} mt-1.5 border-borde font-mono text-sm`}
            spellCheck={false}
          />
          <p id="enlace-vence" className="mt-2 text-sm text-secundario">
            Vence el {fechaHora(invitacion.expiraEn)}. No se vuelve a mostrar: si lo pierdes, genera otro.
          </p>
          <Boton className="mt-3" onClick={() => void copiar()}>
            <Copy aria-hidden className="size-5" />
            {copiado ? 'Enlace copiado' : 'Copiar enlace'}
          </Boton>
          <p className="sr-only" aria-live="polite">
            {copiado ? 'Enlace copiado.' : ''}
          </p>
        </div>
      )}
      <Aviso>{error}</Aviso>
    </>
  )
}

function Membresias({ usuario, empresas, alCambiar }: { usuario: UsuarioAdministrado; empresas: Empresa[]; alCambiar: (ids: string[]) => void }) {
  const [elegida, setElegida] = useState('')
  const [ocupada, setOcupada] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const porId = new Map(empresas.map((e) => [e.id, e]))
  const disponibles = empresas.filter((e) => e.activa && !usuario.empresaIds.includes(e.id))

  async function asignar(evento: FormEvent) {
    evento.preventDefault()
    if (!elegida) {
      setError('Elige la empresa que quieres asignar.')
      return
    }
    setOcupada(elegida)
    setError(null)
    try {
      await asignarEmpresa(usuario.id, elegida)
      alCambiar([...usuario.empresaIds, elegida])
      setElegida('')
    } catch (fallo) {
      setError(mensajeDeFallo(fallo, 'asignó la empresa'))
    } finally {
      setOcupada(null)
    }
  }

  async function quitar(id: string) {
    setOcupada(id)
    setError(null)
    try {
      await quitarEmpresa(usuario.id, id)
      alCambiar(usuario.empresaIds.filter((otra) => otra !== id))
    } catch (fallo) {
      setError(mensajeDeFallo(fallo, 'quitó la empresa'))
    } finally {
      setOcupada(null)
    }
  }

  return (
    <>
      <p className="text-secundario">Ve los equipos de estas empresas. Quitar una le cierra el acceso a sus equipos desde ya.</p>
      {usuario.empresaIds.length === 0 ? (
        <p className="mt-3">Todavía no tiene empresas.</p>
      ) : (
        <ul className="mt-3 grid gap-2">
          {usuario.empresaIds.map((id) => {
            const empresa = porId.get(id)
            return (
              <li key={id} className="flex flex-wrap items-center justify-between gap-2 rounded-md border border-borde/50 p-3">
                <span>
                  {empresa?.nombre ?? 'Empresa desconocida'}
                  {empresa && !empresa.activa && <span className="text-secundario">, inactiva</span>}
                </span>
                <Boton
                  variante="secundario"
                  ocupado={ocupada === id}
                  textoOcupado="Quitando…"
                  aria-label={`Quitar ${empresa?.nombre ?? 'la empresa'}`}
                  onClick={() => void quitar(id)}
                >
                  Quitar
                </Boton>
              </li>
            )
          })}
        </ul>
      )}
      {disponibles.length > 0 && (
        <form onSubmit={(evento) => void asignar(evento)} className="mt-4 flex flex-wrap items-end gap-3">
          <div className="min-w-0 flex-1 basis-60">
            <Seleccion
              id="empresa-nueva"
              etiqueta="Asignar otra empresa"
              valor={elegida}
              alCambiar={setElegida}
              vacia="Elige la empresa"
              opciones={disponibles.map((e) => ({ valor: e.id, texto: e.nombre }))}
            />
          </div>
          <Boton type="submit" variante="secundario" ocupado={ocupada === elegida && elegida !== ''} textoOcupado="Asignando…">
            Asignar empresa
          </Boton>
        </form>
      )}
      <Aviso>{error}</Aviso>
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
