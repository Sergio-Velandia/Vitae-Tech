// Empresas y personas naturales que atiende el técnico: lista, crear, editar, desactivar y reactivar.
// Nada se borra: una empresa inactiva conserva sus equipos, pero sus clientes dejan de verlos.
import { Plus } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { actualizarEmpresa, crearEmpresa, desactivarEmpresa, rutaEmpresa, rutaEmpresas } from '../../api/administracion.ts'
import { pedir } from '../../api/cliente.ts'
import { ErrorApi, ErrorSinConexion, SesionTerminada } from '../../api/errores.ts'
import type { Empresa, ListaPaginada, TipoEmpresa } from '../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { Aviso } from '../../componentes/Aviso.tsx'
import { EstadoVacio } from '../../componentes/EstadoVacio.tsx'
import { Boton, EnlaceBoton } from '../../componentes/Boton.tsx'
import { Campo } from '../../componentes/Campo.tsx'
import { Columnas } from '../../componentes/Columnas.tsx'
import { Opciones } from '../../componentes/Controles.tsx'
import { Formulario } from '../../componentes/Formulario.tsx'
import { TARJETA } from '../../componentes/tarjeta.ts'
import { NOMBRE_TIPO_EMPRESA } from '../../utilidades/formato.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { useFormulario } from '../../utilidades/useFormulario.ts'
import type { Visto } from '../../utilidades/vigencia.ts'
import { EncabezadoAdministracion, EncabezadoDetalle, Seccion } from './comun.tsx'

const LISTA = '/administracion/empresas'
const rutaDe = (empresa: Pick<Empresa, 'id'>) => `${LISTA}/${empresa.id}`

export function PaginaEmpresas() {
  const [consulta, reintentar] = useConsulta<ListaPaginada<Empresa>>(rutaEmpresas())
  return (
    <>
      <EncabezadoAdministracion
        titulo="Empresas"
        accion={
          <EnlaceBoton a={`${LISTA}/nueva`}>
            <Plus aria-hidden className="size-5" />
            Crear empresa
          </EnlaceBoton>
        }
      >
        Las empresas y personas naturales que atiendes. Sus clientes ven solo los equipos de su empresa.
      </EncabezadoAdministracion>
      <div className="mt-6">
        {consulta.estado === 'cargando' && <CargaEnPagina texto="Cargando empresas" />}
        {consulta.estado === 'error' && <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />}
        {consulta.estado === 'lista' && <ListaEmpresas lista={consulta.datos} />}
      </div>
    </>
  )
}

function ListaEmpresas({ lista }: { lista: ListaPaginada<Empresa> }) {
  if (lista.total === 0) {
    return (
      <EstadoVacio titulo="Todavía no hay empresas">
        <p>Crea la primera para registrar sus equipos y darles acceso a sus clientes.</p>
      </EstadoVacio>
    )
  }
  return (
    <>
      <p className="text-secundario">
        {lista.total === 1 ? '1 empresa' : `${lista.total} empresas`}
        {lista.total > lista.elementos.length && `; se muestran las primeras ${lista.elementos.length}`}.
      </p>
      <ul className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        {lista.elementos.map((empresa) => (
          <li key={empresa.id}>
            <Link to={rutaDe(empresa)} className={`flex h-full flex-col gap-1 p-4 hover:border-texto ${TARJETA}`}>
              <span className="text-lg font-semibold">{empresa.nombre}</span>
              <span className="text-sm text-secundario">
                {NOMBRE_TIPO_EMPRESA[empresa.tipo]}. {empresa.activa ? 'Activa' : 'Inactiva: sus clientes no ven sus equipos'}.
              </span>
              <span className="text-sm break-words text-secundario">{empresa.contacto}</span>
            </Link>
          </li>
        ))}
      </ul>
    </>
  )
}

const VACIA = { nombre: '', tipo: '', contacto: '' }

function validar(v: typeof VACIA) {
  const nombre = v.nombre.trim()
  const contacto = v.contacto.trim()
  return {
    nombre: !nombre ? 'Escribe el nombre o la razón social.' : nombre.length < 2 || nombre.length > 200 ? 'Debe tener entre 2 y 200 caracteres.' : undefined,
    tipo: v.tipo ? undefined : 'Elige si es una empresa o una persona natural.',
    contacto: !contacto
      ? 'Escribe un correo o un teléfono de contacto.'
      : contacto.length < 3 || contacto.length > 200
        ? 'Debe tener entre 3 y 200 caracteres.'
        : undefined,
  }
}

function CamposEmpresa({ formulario }: { formulario: ReturnType<typeof useFormulario<typeof VACIA>> }) {
  return (
    <>
      <Columnas>
        <Campo {...formulario.campo('nombre')} etiqueta="Nombre o razón social" maxLength={200} autoComplete="off" />
        <Campo
          {...formulario.campo('contacto')}
          etiqueta="Contacto"
          pista="Un correo o un teléfono. Sale en tus registros, no en los documentos del cliente."
          maxLength={200}
          autoComplete="off"
        />
      </Columnas>
      <Opciones
        {...formulario.campo('tipo')}
        etiqueta="Tipo"
        opciones={(Object.entries(NOMBRE_TIPO_EMPRESA) as [TipoEmpresa, string][]).map(([valor, texto]) => ({ valor, texto }))}
      />
    </>
  )
}

const datos = (v: typeof VACIA) => ({ nombre: v.nombre.trim(), tipo: v.tipo as TipoEmpresa, contacto: v.contacto.trim() })

export function PaginaNuevaEmpresa() {
  const navegar = useNavigate()
  const formulario = useFormulario({ borrador: 'nueva-empresa', inicial: VACIA, validar })

  async function enviar() {
    let creada: Empresa | null = null
    const listo = await formulario.enviar(async (v) => {
      creada = await crearEmpresa(datos(v))
    })
    if (listo && creada) navegar(rutaDe(creada), { state: { aviso: `Creaste ${(creada as Empresa).nombre}.` } })
  }

  return (
    <>
      <EncabezadoDetalle volver={LISTA} textoVolver="Empresas" titulo="Crear empresa">
        Después podrás asignarle clientes desde la página de cada usuario.
      </EncabezadoDetalle>
      <Formulario formulario={formulario} alEnviar={enviar} textoEnviar="Crear empresa" textoOcupado="Creando…" cancelar={LISTA}>
        <CamposEmpresa formulario={formulario} />
      </Formulario>
    </>
  )
}

export function PaginaEmpresa() {
  const { empresaId = '' } = useParams()
  const [consulta, reintentar] = useConsulta<Empresa>(rutaEmpresa(empresaId))
  if (consulta.estado === 'cargando') return <CargaEnPagina texto="Cargando la empresa" />
  if (consulta.estado === 'error') return <ErrorEnPagina error={consulta.error} alReintentar={reintentar} nivel={1} />
  // La key reinicia el formulario cuando la empresa cambia (por ejemplo, al reactivarla).
  return <DetalleEmpresa key={`${consulta.datos.id}-${consulta.datos.version}`} cargada={consulta.datos} alCambiar={reintentar} />
}

const inicialDe = (empresa: Empresa) => ({ nombre: empresa.nombre, tipo: empresa.tipo as string, contacto: empresa.contacto })

const contextoDe = (empresa: Empresa): Visto => ({ activa: { nombre: 'Estado', valor: empresa.activa ? 'Activa' : 'Inactiva' } })

const describir = (v: typeof VACIA): Visto => ({
  nombre: { nombre: 'Nombre o razón social', valor: v.nombre.trim() },
  tipo: { nombre: 'Tipo', valor: NOMBRE_TIPO_EMPRESA[v.tipo as TipoEmpresa] },
  contacto: { nombre: 'Contacto', valor: v.contacto.trim() },
})

function DetalleEmpresa({ cargada, alCambiar }: { cargada: Empresa; alCambiar: () => void }) {
  const navegar = useNavigate()
  // Si alguien la cambió entre tanto, se actualiza aquí sin cerrar el formulario.
  const [empresa, setEmpresa] = useState(cargada)

  async function recargar(): Promise<Empresa> {
    const nueva = await pedir<Empresa>(rutaEmpresa(cargada.id))
    setEmpresa(nueva)
    return nueva
  }

  const formulario = useFormulario({
    borrador: `empresa:${empresa.id}`,
    inicial: inicialDe(empresa),
    validar,
    vigencia: {
      version: empresa.version,
      contexto: contextoDe(empresa),
      describir,
      recargar: async () => {
        const nueva = await recargar()
        return { version: nueva.version, inicial: inicialDe(nueva), contexto: contextoDe(nueva) }
      },
    },
  })

  async function enviar() {
    const listo = await formulario.enviar(async (v, version) => {
      await actualizarEmpresa(empresa.id, { ...datos(v), activa: empresa.activa, version })
    })
    if (listo) navegar(LISTA, { state: { aviso: `Guardaste los cambios de ${formulario.valores.nombre.trim()}.` } })
  }

  return (
    <>
      <EncabezadoDetalle volver={LISTA} textoVolver="Empresas" titulo={empresa.nombre}>
        {NOMBRE_TIPO_EMPRESA[empresa.tipo]}. {empresa.activa ? 'Activa.' : 'Inactiva: sus clientes no ven sus equipos.'}
      </EncabezadoDetalle>
      <Seccion titulo="Datos">
        <Formulario formulario={formulario} alEnviar={enviar} textoEnviar="Guardar cambios" textoOcupado="Guardando…" cancelar={LISTA}>
          <CamposEmpresa formulario={formulario} />
        </Formulario>
      </Seccion>
      <Seccion titulo={empresa.activa ? 'Desactivar' : 'Reactivar'}>
        {empresa.activa ? (
          <>
            <p className="text-secundario">Si dejas de atenderla. Sus equipos y su historial se conservan.</p>
            <EnlaceBoton variante="delicada" a={`${rutaDe(empresa)}/desactivar`} className="mt-3">
              Desactivar empresa
            </EnlaceBoton>
          </>
        ) : (
          <Reactivar empresa={empresa} alReactivar={alCambiar} recargar={recargar} />
        )}
      </Seccion>
    </>
  )
}

function Reactivar({ empresa, alReactivar, recargar }: { empresa: Empresa; alReactivar: () => void; recargar: () => Promise<unknown> }) {
  const [ocupado, setOcupado] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function reactivar() {
    setOcupado(true)
    setError(null)
    try {
      const { id, nombre, tipo, contacto, version } = empresa
      await actualizarEmpresa(id, { nombre, tipo, contacto, activa: true, version })
      alReactivar()
    } catch (fallo) {
      if (fallo instanceof ErrorApi && fallo.status === 409) {
        // Se muestran sus datos nuevos y se decide otra vez, ya sabiendo qué cambió.
        await recargar().catch(() => undefined)
        setError('La empresa cambió entre tanto y no se reactivó. Revisa sus datos y vuelve a intentarlo.')
      } else if (!(fallo instanceof SesionTerminada)) {
        setError(fallo instanceof ErrorSinConexion ? 'No se reactivó: no hubo respuesta del servidor. Vuelve a intentarlo.' : 'No se reactivó por una falla del sistema. Vuelve a intentarlo en un momento.')
      }
      setOcupado(false)
    }
  }

  return (
    <>
      <p className="text-secundario">Sus clientes vuelven a ver sus equipos en cuanto la reactives.</p>
      <Boton variante="secundario" className="mt-3" ocupado={ocupado} textoOcupado="Reactivando…" onClick={() => void reactivar()}>
        Reactivar empresa
      </Boton>
      <Aviso>{error}</Aviso>
    </>
  )
}

export function PaginaDesactivarEmpresa() {
  const { empresaId = '' } = useParams()
  const [consulta, reintentar] = useConsulta<Empresa>(rutaEmpresa(empresaId))
  if (consulta.estado === 'cargando') return <CargaEnPagina texto="Cargando la empresa" />
  if (consulta.estado === 'error') return <ErrorEnPagina error={consulta.error} alReintentar={reintentar} nivel={1} />
  return <DesactivarEmpresa empresa={consulta.datos} />
}

function DesactivarEmpresa({ empresa }: { empresa: Empresa }) {
  const navegar = useNavigate()
  const formulario = useFormulario({ borrador: null, inicial: {}, validar: () => ({}) })

  async function enviar() {
    const listo = await formulario.enviar(() => desactivarEmpresa(empresa.id).then(() => undefined))
    if (listo) navegar(rutaDe(empresa), { state: { aviso: `Desactivaste ${empresa.nombre}. Sus clientes ya no ven sus equipos.` } })
  }

  return (
    <>
      <EncabezadoDetalle volver={rutaDe(empresa)} textoVolver={empresa.nombre} titulo="Desactivar empresa" />
      {empresa.activa ? (
        <>
          <ul className="mt-6 max-w-prose list-disc space-y-1 pl-5">
            <li>Sus clientes dejan de ver sus equipos desde ya, y no podrás invitar a quien solo pertenezca a ella.</li>
            <li>No se borra nada: sus equipos, su historial y sus clientes se conservan.</li>
            <li>Puedes reactivarla cuando quieras.</li>
          </ul>
          <Formulario
            formulario={formulario}
            alEnviar={enviar}
            textoEnviar="Desactivar empresa"
            variante="delicada"
            textoOcupado="Desactivando…"
            cancelar={rutaDe(empresa)}
          >
            {null}
          </Formulario>
        </>
      ) : (
        <div className="mt-6">
          <Aviso tipo="informacion">Esta empresa ya está inactiva.</Aviso>
        </div>
      )}
    </>
  )
}
