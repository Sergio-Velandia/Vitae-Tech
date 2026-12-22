import { Plus } from 'lucide-react'
import { useId, type ReactNode } from 'react'
import { Link, useNavigate } from 'react-router'
import { rutaFicha, rutaLista } from '../api/equipos.ts'
import type { Equipo, ListaPaginada } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import { BuscadorEquipos } from '../componentes/BuscadorEquipos.tsx'
import { EnlaceBoton } from '../componentes/Boton.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { RecorridoServicio } from '../componentes/RecorridoServicio.tsx'
import { cuantoLleva, fecha, SIGUIENTE_ETAPA, textoUltimoServicio } from '../utilidades/formato.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'

/** Cuántos equipos muestra cada lista del panel; el resto está en su lista completa. */
const EN_PANEL = 5

/** /panel: la página de inicio del técnico, con lo que espera por él. Para el cliente no existe. */
export function PaginaPanel() {
  useTitulo('Panel')
  const navegar = useNavigate()
  return (
    <>
      <div className="flex flex-wrap items-end justify-between gap-4">
        <TituloPagina>Panel</TituloPagina>
        <EnlaceBoton a="/equipos/nuevo">
          <Plus aria-hidden className="size-5" />
          Registrar equipo
        </EnlaceBoton>
      </div>
      <BuscadorEquipos
        alBuscar={(texto) => navegar(texto ? `/equipos?${new URLSearchParams({ buscar: texto }).toString()}` : '/equipos')}
      />
      <div className="mt-10 grid items-start gap-x-8 gap-y-12 lg:grid-cols-3">
        <ListaDelPanel
          titulo="Por revisar"
          ruta={rutaLista({ estado: 'pendiente', tamano: EN_PANEL })}
          completa="/revision"
          vacia="Ningún registro de cliente espera tu revisión."
          detalle={(equipo) => `Lo registraron el ${fecha(equipo.registradoEn)}.`}
        />
        <ListaDelPanel
          titulo="Servicios en curso"
          ruta={rutaLista({ atencion: 'en_curso', tamano: EN_PANEL })}
          completa="/equipos?atencion=en_curso"
          vacia="No hay servicios abiertos."
          detalle={detalleEnCurso}
          accion={(equipo) => {
            const siguiente = equipo.ultimoServicio && SIGUIENTE_ETAPA[equipo.ultimoServicio.etapa]
            return siguiente ? { a: `${rutaFicha(equipo)}/servicio/etapa`, texto: siguiente.boton } : null
          }}
        />
        <ListaDelPanel
          titulo="Más de seis meses sin servicio"
          ruta={rutaLista({ atencion: 'sin_servicio', tamano: EN_PANEL })}
          completa="/equipos?atencion=sin_servicio"
          vacia="Todos los equipos activos tuvieron servicio o se registraron en los últimos seis meses."
          detalle={textoUltimoServicio}
        />
      </div>
    </>
  )
}

function detalleEnCurso({ ultimoServicio }: Equipo) {
  if (!ultimoServicio) return null
  return (
    <>
      <RecorridoServicio etapa={ultimoServicio.etapa} className="mt-2 mb-1 max-w-md" />
      <p>{cuantoLleva(ultimoServicio.fecha)}.</p>
    </>
  )
}

interface PropsLista {
  titulo: string
  ruta: string
  completa: string
  vacia: string
  detalle: (equipo: Equipo) => ReactNode
  accion?: (equipo: Equipo) => { a: string; texto: string } | null
}

/** Cada lista carga y falla por su cuenta: si una no responde, las otras dos siguen sirviendo. */
function ListaDelPanel({ titulo, ruta, completa, vacia, detalle, accion }: PropsLista) {
  const id = useId()
  const [consulta, reintentar] = useConsulta<ListaPaginada<Equipo>>(ruta)
  return (
    <section aria-labelledby={id} className="min-w-0">
      <h2 id={id} className="text-xl font-semibold">
        {titulo}
        {consulta.estado === 'lista' && consulta.datos.total > 0 && ` (${consulta.datos.total})`}
      </h2>
      <div className="mt-3">
        {consulta.estado === 'cargando' && <CargaEnPagina texto={titulo} />}
        {consulta.estado === 'error' && <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />}
        {consulta.estado === 'lista' && consulta.datos.total === 0 && <p className="text-secundario">{vacia}</p>}
        {consulta.estado === 'lista' && consulta.datos.total > 0 && (
          <>
            <ul className="border-t border-borde/50">
              {consulta.datos.elementos.map((equipo) => {
                const siguiente = accion?.(equipo)
                return (
                  <li key={equipo.id} className="border-b border-borde/50 py-3">
                    <Link to={rutaFicha(equipo)} className="flex min-h-11 flex-wrap items-center gap-x-2 underline-offset-4 hover:underline">
                      <span className="font-semibold break-words">
                        {equipo.marca} {equipo.modelo}
                      </span>
                      <span className="font-mono text-sm whitespace-nowrap" translate="no">
                        {equipo.codigoQr}
                      </span>
                    </Link>
                    <p className="text-sm text-secundario">{equipo.empresaNombre}</p>
                    <div className="text-sm">{detalle(equipo)}</div>
                    {siguiente && (
                      <EnlaceBoton variante="secundario" a={siguiente.a} className="mt-2">
                        <span>
                          {siguiente.texto} <span className="sr-only">de {equipo.codigoQr}</span>
                        </span>
                      </EnlaceBoton>
                    )}
                  </li>
                )
              })}
            </ul>
            {consulta.datos.total > consulta.datos.elementos.length && (
              <Link to={completa} className="mt-2 inline-flex min-h-11 items-center font-semibold underline underline-offset-4">
                Ver los {consulta.datos.total}
                <span className="sr-only">: {titulo}</span>
              </Link>
            )}
          </>
        )}
      </div>
    </section>
  )
}
