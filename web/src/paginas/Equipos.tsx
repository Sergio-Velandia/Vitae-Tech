import { Plus } from 'lucide-react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { rutaLista, TAMANO_LISTA } from '../api/equipos.ts'
import type { Atencion, Equipo, ListaPaginada } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import { EstadoVacio } from '../arranque/Pantallas.tsx'
import { EnlaceArranque } from '../arranque/RecuadroArranque.tsx'
import { BuscadorEquipos } from '../componentes/BuscadorEquipos.tsx'
import { EnlaceBoton } from '../componentes/Boton.tsx'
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

/** Ruta de la lista con la vista, la búsqueda y la página dadas (la página 1 no se escribe). */
function rutaDePagina(vista: Vista, buscar: string, pagina: number): string {
  const parametros = new URLSearchParams()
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
  useTitulo(TITULOS[vista])
  const [consulta, reintentar] = useConsulta<ListaPaginada<Equipo>>(
    rutaLista({ pagina, buscar, estado: porRevisar ? 'pendiente' : undefined, atencion: porAtender }),
  )
  const esAdmin = usuario.rol === 'admin'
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
      <p className="mt-2 max-w-prose text-secundario">{descripcion(vista, esAdmin, variasEmpresas)}</p>

      {/* La key reinicia el campo cuando la búsqueda cambia desde fuera (atrás, adelante, quitar búsqueda). */}
      <BuscadorEquipos key={buscar} inicial={buscar} alBuscar={(texto) => navegar(rutaDePagina(vista, texto, 1))} />

      <div className="mt-6">
        {consulta.estado === 'cargando' && <CargaEnPagina texto="Cargando equipos" />}
        {consulta.estado === 'error' && <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />}
        {consulta.estado === 'lista' && (
          <Resultados
            lista={consulta.datos}
            vista={vista}
            esAdmin={esAdmin}
            buscar={buscar}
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
  vista: Vista
  esAdmin: boolean
  buscar: string
  pagina: number
  variasEmpresas: boolean
}

function Resultados({ lista, vista, esAdmin, buscar, pagina, variasEmpresas }: PropsResultados) {
  const totalPaginas = Math.max(1, Math.ceil(lista.total / TAMANO_LISTA))

  if (lista.total === 0 && buscar) {
    return (
      <EstadoVacio titulo="Ningún equipo coincide" accion={<EnlaceArranque a={rutaDePagina(vista, '', 1)}>Quitar la búsqueda</EnlaceArranque>}>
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
        accion={<EnlaceArranque a={rutaDePagina(vista, buscar, 1)}>Ir a la primera página</EnlaceArranque>}
      >
        <p>La lista tiene {totalPaginas === 1 ? 'una página' : `${totalPaginas} páginas`}.</p>
      </EstadoVacio>
    )
  }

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
      <ul className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        {lista.elementos.map((equipo) => (
          <li key={equipo.id}>
            <TarjetaEquipo equipo={equipo} conEmpresa={variasEmpresas} />
          </li>
        ))}
      </ul>
      {totalPaginas > 1 && <Paginas vista={vista} buscar={buscar} pagina={pagina} total={totalPaginas} />}
    </>
  )
}

const CLASES_PAGINA = 'inline-flex min-h-11 items-center rounded-md border px-4 font-semibold'

function Paginas({ vista, buscar, pagina, total }: { vista: Vista; buscar: string; pagina: number; total: number }) {
  return (
    <nav aria-label="Páginas de la lista" className="mt-6 flex flex-wrap items-center gap-3">
      {pagina > 1 ? (
        <Link to={rutaDePagina(vista, buscar, pagina - 1)} className={`${CLASES_PAGINA} border-borde hover:border-texto`}>
          Página anterior
        </Link>
      ) : null}
      <span className="text-secundario">
        Página {pagina} de {total}
      </span>
      {pagina < total ? (
        <Link to={rutaDePagina(vista, buscar, pagina + 1)} className={`${CLASES_PAGINA} border-borde hover:border-texto`}>
          Página siguiente
        </Link>
      ) : null}
    </nav>
  )
}
