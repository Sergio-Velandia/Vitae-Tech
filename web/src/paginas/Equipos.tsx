import { Plus, Search } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router'
import { rutaLista, TAMANO_LISTA } from '../api/equipos.ts'
import type { Equipo, ListaPaginada } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import { EstadoVacio } from '../arranque/Pantallas.tsx'
import { EnlaceArranque } from '../arranque/RecuadroArranque.tsx'
import { Boton, EnlaceBoton } from '../componentes/Boton.tsx'
import { Campo } from '../componentes/Campo.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { useUsuario } from '../sesion/contexto.ts'
import { NOMBRE_ESTADO, NOMBRE_TIPO_EQUIPO } from '../utilidades/formato.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'

function paginaDe(texto: string | null): number {
  const numero = Number(texto)
  return Number.isInteger(numero) && numero >= 1 ? numero : 1
}

/** Ruta de la lista con la búsqueda y la página dadas (la página 1 no se escribe). */
function rutaDePagina(base: string, buscar: string, pagina: number): string {
  const parametros = new URLSearchParams()
  if (buscar) parametros.set('buscar', buscar)
  if (pagina > 1) parametros.set('pagina', String(pagina))
  const consulta = parametros.toString()
  return consulta ? `${base}?${consulta}` : base
}

/**
 * Lista de equipos: los de las empresas del cliente o, para el técnico, todos. La página y la búsqueda van en la URL.
 * Con porRevisar, solo los pendientes: los que registró un cliente y esperan que el técnico los confirme o rechace.
 */
export function PaginaEquipos({ porRevisar = false }: { porRevisar?: boolean }) {
  const titulo = porRevisar ? 'Por revisar' : 'Equipos'
  useTitulo(titulo)
  const usuario = useUsuario()
  const [parametros] = useSearchParams()
  const pagina = paginaDe(parametros.get('pagina'))
  const buscar = (parametros.get('buscar') ?? '').trim()
  const base = porRevisar ? '/revision' : '/equipos'
  const [consulta, reintentar] = useConsulta<ListaPaginada<Equipo>>(
    rutaLista(pagina, buscar, porRevisar ? 'pendiente' : undefined),
  )
  const variasEmpresas = usuario.rol === 'admin' || usuario.empresas.length > 1

  return (
    <>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <TituloPagina>{titulo}</TituloPagina>
        {!porRevisar && (
          <EnlaceBoton a="/equipos/nuevo">
            <Plus aria-hidden className="size-5" />
            Registrar equipo
          </EnlaceBoton>
        )}
      </div>
      <p className="mt-2 max-w-prose text-secundario">
        {porRevisar
          ? 'Los equipos que registraron los clientes. Abre uno para confirmarlo o rechazarlo.'
          : usuario.rol === 'admin'
            ? 'Todos los equipos de todas las empresas.'
            : variasEmpresas
              ? 'Los equipos de tus empresas. Abre uno para ver su ficha y su línea de vida.'
              : 'Los equipos de tu empresa. Abre uno para ver su ficha y su línea de vida.'}
      </p>

      {/* La key reinicia el campo cuando la búsqueda cambia desde fuera (atrás, adelante, quitar búsqueda). */}
      <Busqueda key={buscar} inicial={buscar} />

      <div className="mt-6">
        {consulta.estado === 'cargando' && <CargaEnPagina texto="Cargando equipos" />}
        {consulta.estado === 'error' && <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />}
        {consulta.estado === 'lista' && (
          <Resultados
            lista={consulta.datos}
            base={base}
            porRevisar={porRevisar}
            buscar={buscar}
            pagina={pagina}
            variasEmpresas={variasEmpresas}
          />
        )}
      </div>
    </>
  )
}

function Busqueda({ inicial }: { inicial: string }) {
  const [, setParametros] = useSearchParams()
  const [texto, setTexto] = useState(inicial)

  function buscar(evento: FormEvent) {
    evento.preventDefault()
    const limpio = texto.trim()
    // Buscar vuelve a la página 1.
    setParametros(limpio ? { buscar: limpio } : {})
  }

  return (
    <search className="mt-6 block max-w-xl">
      <form onSubmit={buscar} className="flex flex-wrap items-end gap-3">
        <div className="min-w-0 flex-1 basis-60">
          <Campo
            id="buscar"
            etiqueta="Buscar por código"
            pista="El código VT de la etiqueta, completo o una parte."
            valor={texto}
            alCambiar={setTexto}
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
            maxLength={100}
            placeholder="VT-TREB0001"
          />
        </div>
        <Boton type="submit" variante="secundario">
          <Search aria-hidden className="size-5" />
          Buscar
        </Boton>
      </form>
    </search>
  )
}

interface PropsResultados {
  lista: ListaPaginada<Equipo>
  base: string
  porRevisar: boolean
  buscar: string
  pagina: number
  variasEmpresas: boolean
}

function Resultados({ lista, base, porRevisar, buscar, pagina, variasEmpresas }: PropsResultados) {
  const totalPaginas = Math.max(1, Math.ceil(lista.total / TAMANO_LISTA))

  if (lista.total === 0 && buscar) {
    return (
      <EstadoVacio titulo="Ningún equipo coincide" accion={<EnlaceArranque a={base}>Quitar la búsqueda</EnlaceArranque>}>
        <p>
          No hay equipos con <span translate="no">“{buscar}”</span> en su código.
        </p>
        <p>Revisa el código en la etiqueta del equipo.</p>
      </EstadoVacio>
    )
  }
  if (lista.total === 0 && porRevisar) {
    return (
      <EstadoVacio titulo="Nada por revisar">
        <p>Cuando un cliente registre un equipo, aparecerá aquí para que lo confirmes o lo rechaces.</p>
      </EstadoVacio>
    )
  }
  if (lista.total === 0) {
    return (
      <EstadoVacio titulo="Todavía no hay equipos">
        <p>Cuando registres un equipo, o el técnico registre uno de tu empresa, aparecerá aquí.</p>
      </EstadoVacio>
    )
  }
  if (lista.elementos.length === 0) {
    return (
      <EstadoVacio
        titulo="Esta página está vacía"
        accion={<EnlaceArranque a={rutaDePagina(base, buscar, 1)}>Ir a la primera página</EnlaceArranque>}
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
            con <span translate="no">“{buscar}”</span> en su código
          </>
        )}
        .
      </p>
      <ul className="mt-3 grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        {lista.elementos.map((equipo) => (
          <li key={equipo.id}>
            <Link
              to={`/equipos/${encodeURIComponent(equipo.codigoQr)}`}
              className="flex h-full flex-col gap-1 rounded-md border border-borde/50 bg-panel p-4 hover:border-texto"
            >
              <span className="font-mono text-sm" translate="no">
                {equipo.codigoQr}
              </span>
              <span className="text-lg font-semibold">
                {equipo.marca} {equipo.modelo}
              </span>
              <span className="text-sm text-secundario">
                {NOMBRE_TIPO_EQUIPO[equipo.tipo]}. {NOMBRE_ESTADO[equipo.estado]}.
              </span>
              {variasEmpresas && <span className="text-sm text-secundario">{equipo.empresaNombre}</span>}
            </Link>
          </li>
        ))}
      </ul>
      {totalPaginas > 1 && <Paginas base={base} buscar={buscar} pagina={pagina} total={totalPaginas} />}
    </>
  )
}

const CLASES_PAGINA = 'inline-flex min-h-11 items-center rounded-md border px-4 font-semibold'

function Paginas({ base, buscar, pagina, total }: { base: string; buscar: string; pagina: number; total: number }) {
  return (
    <nav aria-label="Páginas de la lista" className="mt-6 flex flex-wrap items-center gap-3">
      {pagina > 1 ? (
        <Link to={rutaDePagina(base, buscar, pagina - 1)} className={`${CLASES_PAGINA} border-borde hover:border-texto`}>
          Página anterior
        </Link>
      ) : null}
      <span className="text-secundario">
        Página {pagina} de {total}
      </span>
      {pagina < total ? (
        <Link to={rutaDePagina(base, buscar, pagina + 1)} className={`${CLASES_PAGINA} border-borde hover:border-texto`}>
          Página siguiente
        </Link>
      ) : null}
    </nav>
  )
}
