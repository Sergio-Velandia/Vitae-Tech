import { Plus } from 'lucide-react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { rutaLista, TAMANO_LISTA } from '../api/equipos.ts'
import type { Atencion, Equipo, ListaPaginada } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import { BuscadorEquipos } from '../componentes/BuscadorEquipos.tsx'
import { EnlaceBoton } from '../componentes/Boton.tsx'
import { EstadoVacio } from '../componentes/EstadoVacio.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { TarjetaEquipo } from '../componentes/TarjetaEquipo.tsx'
import { useUsuario } from '../sesion/contexto.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'

function paginaDe(texto: string | null): number {
  const numero = Number(texto)
  return Number.isInteger(numero) && numero >= 1 ? numero : 1
}

type Vista = 'todos' | 'revision' | Atencion

const TITULOS: Record<Vista, string> = {
  todos: 'Equipos',
  revision: 'Por revisar',
  en_curso: 'Servicios en curso',
  sin_servicio: 'Más de seis meses sin servicio',
}

function descripcion(vista: Vista, esAdmin: boolean, variasEmpresas: boolean): string {
  if (vista === 'revision') return 'Los equipos que registraron los clientes. Abre uno para confirmarlo o rechazarlo.'
  if (vista === 'en_curso') return 'Los equipos con un servicio abierto, del que ingresó primero al más reciente.'
  if (vista === 'sin_servicio') {
    return 'Los equipos activos sin servicio abierto, contando desde la última entrega o desde el alta. Primero el que lleva más tiempo.'
  }
  if (esAdmin) return 'Todos los equipos de todas las empresas.'
  return `Los equipos de ${variasEmpresas ? 'tus empresas' : 'tu empresa'}. Abre uno para ver su ficha y su línea de vida.`
}

/** Lo que filtra la lista: la vista, la empresa y la búsqueda. */
interface Filtro {
  vista: Vista
  empresa: string
  buscar: string
}

/** Ruta de la lista con el filtro y la página dados (la página 1 no se escribe). */
function rutaDePagina({ vista, empresa, buscar }: Filtro, pagina = 1): string {
  const parametros = new URLSearchParams()
  if (empresa) parametros.set('empresa', empresa)
  if (vista === 'en_curso' || vista === 'sin_servicio') parametros.set('atencion', vista)
  if (buscar) parametros.set('buscar', buscar)
  if (pagina > 1) parametros.set('pagina', String(pagina))
  const consulta = parametros.toString()
  const base = vista === 'revision' ? '/revision' : '/equipos'
  return consulta ? `${base}?${consulta}` : base
}

/**
 * Lista de equipos: los de las empresas del cliente o, para el técnico, todos. La vista, la búsqueda y la página van en
 * la URL. Con porRevisar, solo los pendientes: los que registró un cliente y esperan que el técnico los confirme o rechace.
 */
export function PaginaEquipos({ porRevisar = false }: { porRevisar?: boolean }) {
  const usuario = useUsuario()
  const navegar = useNavigate()
  const [parametros] = useSearchParams()
  const pagina = paginaDe(parametros.get('pagina'))
  const buscar = (parametros.get('buscar') ?? '').trim()
  const atencion = parametros.get('atencion')
  const porAtender = !porRevisar && (atencion === 'en_curso' || atencion === 'sin_servicio') ? atencion : undefined
  const vista: Vista = porRevisar ? 'revision' : (porAtender ?? 'todos')
  const empresa = parametros.get('empresa') ?? ''
  const filtro: Filtro = { vista, empresa, buscar }
  useTitulo(TITULOS[vista])
  const [consulta, reintentar] = useConsulta<ListaPaginada<Equipo>>(
    rutaLista({ pagina, buscar, estado: porRevisar ? 'pendiente' : undefined, atencion: porAtender, empresaId: empresa || undefined }),
  )
  const esAdmin = usuario.rol === 'admin'
  // En las listas por atender, que casi siempre son cortas, el buscador ocuparía más que los resultados.
  const conBuscador = vista === 'todos' || buscar !== '' || (consulta.estado === 'lista' && consulta.datos.total > TAMANO_LISTA)
  const variasEmpresas = esAdmin || usuario.empresas.length > 1

  return (
    <>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <TituloPagina>{TITULOS[vista]}</TituloPagina>
        {vista === 'todos' && (
          <EnlaceBoton a="/equipos/nuevo">
            <Plus aria-hidden className="size-5" />
            Registrar equipo
          </EnlaceBoton>
        )}
      </div>
      {empresa ? (
        <p className="mt-2 max-w-prose text-secundario">
          Solo los de una empresa.{' '}
          <Link to={rutaDePagina({ ...filtro, empresa: '' })} className="font-semibold text-texto underline underline-offset-4">
            Ver los de todas
          </Link>
        </p>
      ) : (
        <p className="mt-2 max-w-prose text-secundario">{descripcion(vista, esAdmin, variasEmpresas)}</p>
      )}

      {/* La key reinicia el campo cuando la búsqueda cambia desde fuera (atrás, adelante, quitar búsqueda). */}
      {conBuscador && <BuscadorEquipos key={buscar} inicial={buscar} alBuscar={(texto) => navegar(rutaDePagina({ ...filtro, buscar: texto }))} />}

      <div className="mt-6">
        {consulta.estado === 'cargando' && <CargaEnPagina texto="Cargando equipos" />}
        {consulta.estado === 'error' && <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />}
        {consulta.estado === 'lista' && (
          <Resultados
            lista={consulta.datos}
            filtro={filtro}
            esAdmin={esAdmin}
            pagina={pagina}
            variasEmpresas={variasEmpresas}
          />
        )}
      </div>
    </>
  )
}

/** Qué decir cuando la vista no tiene equipos, sin búsqueda de por medio. */
const VACIAS: Record<Vista, { titulo: string; texto: string }> = {
  todos: {
    titulo: 'Todavía no hay equipos',
    texto: 'Cuando registres un equipo, o el técnico registre uno de tu empresa, aparecerá aquí.',
  },
  revision: {
    titulo: 'Nada por revisar',
    texto: 'Cuando un cliente registre un equipo, aparecerá aquí para que lo confirmes o lo rechaces.',
  },
  en_curso: { titulo: 'No hay servicios abiertos', texto: 'Los servicios se abren desde la ficha de cada equipo.' },
  sin_servicio: {
    titulo: 'Ningún equipo está atrasado',
    texto: 'Todos los equipos activos tuvieron servicio o se registraron en los últimos seis meses.',
  },
}

interface PropsResultados {
  lista: ListaPaginada<Equipo>
  filtro: Filtro
  esAdmin: boolean
  pagina: number
  variasEmpresas: boolean
}

function Resultados({ lista, filtro, esAdmin, pagina, variasEmpresas }: PropsResultados) {
  const { vista, buscar } = filtro
  const totalPaginas = Math.max(1, Math.ceil(lista.total / TAMANO_LISTA))

  if (lista.total === 0 && buscar) {
    return (
      <EstadoVacio titulo="Ningún equipo coincide" accion={<EnlaceBoton variante="secundario" a={rutaDePagina({ ...filtro, buscar: '' })}>Quitar la búsqueda</EnlaceBoton>}>
        <p>
          No hay equipos con <span translate="no">“{buscar}”</span>
          {esAdmin ? ' en sus datos.' : ' en su código.'}
        </p>
        <p>
          {esAdmin
            ? 'Prueba con menos palabras o con el serial: cada equipo debe tener todas las que escribas.'
            : 'Revisa el código en la etiqueta del equipo.'}
        </p>
      </EstadoVacio>
    )
  }
  if (lista.total === 0) {
    return (
      <EstadoVacio titulo={VACIAS[vista].titulo}>
        <p>{VACIAS[vista].texto}</p>
      </EstadoVacio>
    )
  }
  if (lista.elementos.length === 0) {
    return (
      <EstadoVacio
        titulo="Esta página está vacía"
        accion={<EnlaceBoton variante="secundario" a={rutaDePagina(filtro)}>Ir a la primera página</EnlaceBoton>}
      >
        <p>La lista tiene {totalPaginas === 1 ? 'una página' : `${totalPaginas} páginas`}.</p>
      </EstadoVacio>
    )
  }

  // Las vistas por atender van por antigüedad, no por empresa.
  const porEmpresa = variasEmpresas && (vista === 'todos' || vista === 'revision') ? agrupar(lista.elementos) : null

  return (
    <>
      <p className="text-secundario" aria-live="polite">
        {lista.total === 1 ? '1 equipo' : `${lista.total} equipos`}
        {buscar && (
          <>
            {' '}
            con <span translate="no">“{buscar}”</span>
            {esAdmin ? '' : ' en su código'}
          </>
        )}
        .
      </p>
      {porEmpresa ? (
        // Quien tiene varias empresas las ve por separado: la API ya las entrega juntas y en orden.
        porEmpresa.map(({ id, nombre, equipos }) => (
          <section key={id} aria-labelledby={`empresa-${id}`} className="mt-8 first-of-type:mt-4">
            <div className="flex flex-wrap items-center justify-between gap-x-4">
              <h2 id={`empresa-${id}`} className="text-xl font-semibold break-words">
                {nombre}
              </h2>
              {!filtro.empresa && porEmpresa.length > 1 && (
                <Link
                  to={rutaDePagina({ ...filtro, empresa: id })}
                  className="inline-flex min-h-11 items-center text-sm text-secundario underline underline-offset-4 hover:text-texto"
                >
                  Ver solo esta empresa<span className="sr-only">: {nombre}</span>
                </Link>
              )}
            </div>
            <Tarjetas equipos={equipos} conEmpresa={false} />
          </section>
        ))
      ) : (
        <Tarjetas equipos={lista.elementos} conEmpresa={variasEmpresas} />
      )}
      {totalPaginas > 1 && <Paginas filtro={filtro} pagina={pagina} total={totalPaginas} />}
    </>
  )
}

function Tarjetas({ equipos, conEmpresa }: { equipos: Equipo[]; conEmpresa: boolean }) {
  return (
    <ul className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
      {equipos.map((equipo) => (
        <li key={equipo.id}>
          <TarjetaEquipo equipo={equipo} conEmpresa={conEmpresa} />
        </li>
      ))}
    </ul>
  )
}

/** Los equipos de la página, juntos por empresa y en el orden en que llegaron. */
function agrupar(equipos: Equipo[]) {
  const grupos = new Map<string, { id: string; nombre: string; equipos: Equipo[] }>()
  for (const equipo of equipos) {
    const grupo = grupos.get(equipo.empresaId) ?? { id: equipo.empresaId, nombre: equipo.empresaNombre, equipos: [] }
    grupo.equipos.push(equipo)
    grupos.set(equipo.empresaId, grupo)
  }
  return [...grupos.values()]
}

const CLASES_PAGINA = 'inline-flex min-h-11 items-center rounded-md border px-4 font-semibold'

function Paginas({ filtro, pagina, total }: { filtro: Filtro; pagina: number; total: number }) {
  return (
    <nav aria-label="Páginas de la lista" className="mt-6 flex flex-wrap items-center gap-3">
      {pagina > 1 ? (
        <Link to={rutaDePagina(filtro, pagina - 1)} className={`${CLASES_PAGINA} border-borde hover:border-texto`}>
          Página anterior
        </Link>
      ) : null}
      <span className="text-secundario">
        Página {pagina} de {total}
      </span>
      {pagina < total ? (
        <Link to={rutaDePagina(filtro, pagina + 1)} className={`${CLASES_PAGINA} border-borde hover:border-texto`}>
          Página siguiente
        </Link>
      ) : null}
    </nav>
  )
}
