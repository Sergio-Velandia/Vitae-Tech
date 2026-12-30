import { ChevronDown, ChevronLeft, Download } from 'lucide-react'
import { useEffect, useState, type ReactNode } from 'react'
import { Link, useLocation, useParams } from 'react-router'
import { ErrorApi, ErrorSinConexion, SesionTerminada } from '../api/errores.ts'
import { descargarHistorialPdf, rutaEquipo, rutaEtiqueta, rutaFicha, rutaFoto } from '../api/equipos.ts'
import type { Equipo, FichaTecnica, TrasladoReservado } from '../api/tipos.ts'
import { CargaEnPagina, EquipoNoEncontrado, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import { Aviso } from '../componentes/Aviso.tsx'
import { Boton, EnlaceBoton } from '../componentes/Boton.tsx'
import { BotonPdfDelTraslado } from '../componentes/BotonPdfDelTraslado.tsx'
import { ImagenProtegida } from '../componentes/ImagenProtegida.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { LineaDeVida } from '../componentes/LineaDeVida.tsx'
import { RecorridoServicio } from '../componentes/RecorridoServicio.tsx'
import { EtiquetaEstado } from '../componentes/TarjetaEquipo.tsx'
import { useUsuario } from '../sesion/contexto.ts'
import {
  anclaDeServicio,
  ETAPA_PARA_EL_CLIENTE,
  conServicioAbierto,
  cuantoLleva,
  dia,
  fecha,
  NOMBRE_ALMACENAMIENTO,
  NOMBRE_ESTADO_FISICO,
  NOMBRE_TIPO_EQUIPO,
  numeroOrden,
  SIGUIENTE_ETAPA,
  siNo,
  textoUltimoServicio,
} from '../utilidades/formato.ts'
import { guardarArchivo } from '../utilidades/guardarArchivo.ts'
import { useArchivo } from '../utilidades/useArchivo.ts'
import { TARJETA } from '../componentes/tarjeta.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'
import { BAJA_CON_SERVICIO } from './acciones/AccionesDeUnTexto.tsx'
import { copiaParaElAlta, incompleto } from './acciones/datosDelEquipo.ts'

/** /equipos/:codigo: la página que abre el QR de la etiqueta. */
export function PaginaFichaEquipo() {
  const { codigo: delEnlace = '' } = useParams()
  const codigo = delEnlace.trim().toUpperCase()
  const [consulta, reintentar] = useConsulta<Equipo>(rutaEquipo(codigo))

  if (consulta.estado === 'cargando') return <CargaEnPagina texto={`Cargando el equipo ${codigo}`} />
  if (consulta.estado === 'error') {
    return consulta.error instanceof ErrorApi && consulta.error.status === 404 ? (
      <EquipoNoEncontrado codigo={codigo} />
    ) : (
      <ErrorEnPagina error={consulta.error} alReintentar={reintentar} nivel={1} />
    )
  }
  return <Ficha equipo={consulta.datos} />
}

function Ficha({ equipo }: { equipo: Equipo }) {
  useTitulo(`${equipo.codigoQr}, ${equipo.marca} ${equipo.modelo}`)
  const esAdmin = useUsuario().rol === 'admin'
  // Lo que se acaba de hacer en una página de acción ("Registraste el diagnóstico…").
  // Por debajo de 1024 px los datos van plegados: lo que se busca con el celular es el servicio y la línea de vida.
  const [conDatos, setConDatos] = useState(false)
  const llegada = useLocation().state as { aviso?: string; traslado?: Pick<TrasladoReservado, 'id' | 'empresaOrigenNombre'> } | null

  // Al llegar desde la lista el foco quedó en el contenido mientras cargaba: pasa al título cuando aparece.
  useEffect(() => {
    if (document.activeElement?.id === 'contenido') document.querySelector<HTMLElement>('#contenido h1')?.focus()
  }, [])

  return (
    <>
      <Link to="/equipos" className="-ml-1 inline-flex min-h-11 items-center gap-1 pr-2 text-secundario hover:text-texto">
        <ChevronLeft aria-hidden className="size-5" />
        Lista de equipos
      </Link>

      <header className="mt-2 flex flex-wrap items-end justify-between gap-x-8 gap-y-4">
        <div>
          <p className="font-mono text-lg" translate="no">
            {equipo.codigoQr}
          </p>
          <TituloPagina>
            {equipo.marca} {equipo.modelo}
          </TituloPagina>
          <p className="mt-2 flex flex-wrap items-center gap-x-3 gap-y-2 text-secundario">
            <span>
              {NOMBRE_TIPO_EQUIPO[equipo.tipo]} de {equipo.empresaNombre}
            </span>
            <EtiquetaEstado estado={equipo.estado} />
          </p>
        </div>
        {/* Un equipo sin confirmar no tiene PDF: nadie ha comprobado sus datos. */}
        {(equipo.estado === 'activo' || equipo.estado === 'de_baja') && <BotonPdf equipo={equipo} principal={!esAdmin} />}
      </header>

      {llegada?.aviso && (
        <div className="mt-6">
          <Aviso tipo="informacion">{llegada.aviso}</Aviso>
          {llegada.traslado && <BotonPdfDelTraslado traslado={llegada.traslado} className="mt-4" />}
        </div>
      )}
      <LoQueSigue equipo={equipo} esAdmin={esAdmin} />

      <button
        type="button"
        aria-expanded={conDatos}
        aria-controls="datos"
        onClick={() => setConDatos((valor) => !valor)}
        className="mt-6 flex min-h-12 w-full items-center justify-between gap-3 border-y border-borde/50 text-left font-semibold lg:hidden"
      >
        Ficha técnica, etiqueta y foto
        <ChevronDown aria-hidden className={`size-5 text-secundario ${conDatos ? 'rotate-180' : ''}`} />
      </button>
      <div id="datos" className={`mt-8 gap-x-10 gap-y-8 lg:grid lg:grid-cols-[20rem_minmax(0,1fr)] ${conDatos ? 'grid' : 'hidden'}`}>
        <div className="flex flex-col gap-8">
          <EtiquetaActivo equipo={equipo} />
          <FotoEquipo equipo={equipo} esAdmin={esAdmin} />
        </div>
        <div className="flex flex-col gap-8">
          {esAdmin && (equipo.estado === 'activo' || equipo.estado === 'de_baja') && (
            <div>
              <EnlaceBoton variante="secundario" a={`${rutaFicha(equipo)}/corregir`}>
                Corregir datos del equipo
              </EnlaceBoton>
            </div>
          )}
          <Seccion titulo="Datos del equipo" enTarjeta>
            <Datos>
              <Dato nombre="Tipo">{NOMBRE_TIPO_EQUIPO[equipo.tipo]}</Dato>
              <Dato nombre="Marca">{equipo.marca}</Dato>
              <Dato nombre="Modelo">{equipo.modelo}</Dato>
              <Dato nombre="Serial" mono>
                {equipo.serial}
              </Dato>
              <Dato nombre="Código interno" mono>
                {equipo.codigoInterno}
              </Dato>
              <Dato nombre="Empresa">{equipo.empresaNombre}</Dato>
              <Dato nombre="Registrado el">{equipo.registradoEn && fecha(equipo.registradoEn)}</Dato>
              {equipo.registradoEn !== equipo.enLaEmpresaDesde && (
                <Dato nombre={esAdmin ? 'En esta empresa desde' : 'En tu empresa desde'}>{fecha(equipo.enLaEmpresaDesde)}</Dato>
              )}
            </Datos>
          </Seccion>
          <Seccion titulo="Ficha técnica" enTarjeta>
            {equipo.ficha ? (
              <DatosFicha ficha={equipo.ficha} />
            ) : (
              <p className="text-secundario">
                {equipo.estado === 'pendiente'
                  ? 'La completa el técnico al confirmar el equipo.'
                  : equipo.estado === 'activo'
                    ? 'Este equipo se registró antes de la ficha técnica y todavía no la tiene.'
                    : 'Este equipo no llegó a tener ficha técnica.'}
              </p>
            )}
          </Seccion>
        </div>
      </div>

      <LineaDeVida equipo={equipo} />

      <div className="mt-8 grid items-start gap-6 empty:hidden lg:auto-cols-fr lg:grid-flow-col">
        {esAdmin && equipo.estado === 'activo' && (
          <section aria-labelledby="trasladar" className={`p-4 sm:p-5 ${TARJETA}`}>
            <h2 id="trasladar" className="text-xl font-semibold">
              Trasladar a otra empresa
            </h2>
            {conServicioAbierto(equipo) ? (
              <p className="mt-1 text-secundario">Tiene un servicio sin entregar: registra la entrega y después trasládalo.</p>
            ) : (
              <>
                <p className="mt-1 text-secundario">Si el equipo cambia de dueño. La empresa nueva no recibe el historial de {equipo.empresaNombre}.</p>
                <EnlaceBoton variante="secundario" a={`${rutaFicha(equipo)}/trasladar`} className="mt-3">
                  Trasladar el equipo
                </EnlaceBoton>
              </>
            )}
          </section>
        )}

        {(equipo.estado === 'activo' || equipo.estado === 'pendiente') && (
          <section aria-labelledby="baja" className={`p-4 sm:p-5 ${TARJETA}`}>
            <h2 id="baja" className="text-xl font-semibold">
              Dar de baja
            </h2>
            {!esAdmin && conServicioAbierto(equipo) ? (
              <p className="mt-1 text-secundario">{BAJA_CON_SERVICIO}</p>
            ) : (
              <>
                <p className="mt-1 text-secundario">
                  Si el equipo ya no se usa. No se borra: queda de baja con toda su línea de vida.
                </p>
                <EnlaceBoton variante="delicada" a={`${rutaFicha(equipo)}/baja`} className="mt-3">
                  Dar de baja el equipo
                </EnlaceBoton>
              </>
            )}
          </section>
        )}
      </div>
    </>
  )
}

/** Lo primero de la ficha: el servicio en curso (para los dos roles) y, para el técnico, lo que sigue por hacer. */
function LoQueSigue({ equipo, esAdmin }: { equipo: Equipo; esAdmin: boolean }) {
  if (equipo.estado === 'pendiente') {
    return esAdmin ? (
      <Acciones titulo="Por revisar">
        <p className="text-secundario">
          Lo registró un cliente. {incompleto(equipo) ? 'Completa sus datos para confirmarlo.' : 'Revisa sus datos antes de confirmarlo.'}
        </p>
        <QueLePasa equipo={equipo} />
        <div className="mt-3 flex flex-wrap gap-3">
          {incompleto(equipo) ? (
            <EnlaceBoton a={`${rutaFicha(equipo)}/confirmar/ajustar`}>Completar los datos y confirmar</EnlaceBoton>
          ) : (
            <>
              <EnlaceBoton a={`${rutaFicha(equipo)}/confirmar`}>Confirmar equipo</EnlaceBoton>
              <EnlaceBoton variante="secundario" a={`${rutaFicha(equipo)}/confirmar/ajustar`}>
                Ajustar los datos y confirmar
              </EnlaceBoton>
            </>
          )}
          <EnlaceBoton variante="delicada" a={`${rutaFicha(equipo)}/rechazar`}>
            Rechazar registro
          </EnlaceBoton>
        </div>
      </Acciones>
    ) : (
      <Acciones titulo="En espera del técnico">
        <p className="text-secundario">Cuando complete los datos y confirme el equipo, podrás ver aquí sus servicios.</p>
        <QueLePasa equipo={equipo} />
      </Acciones>
    )
  }
  if (equipo.estado === 'rechazado') return <Rechazado equipo={equipo} esAdmin={esAdmin} />
  const servicio = equipo.ultimoServicio
  if (!servicio || servicio.etapa === 'entrega') {
    return esAdmin && equipo.estado === 'activo' ? (
      <Acciones titulo="Servicio">
        <p className="text-secundario">{textoUltimoServicio(equipo)}</p>
        <EnlaceBoton a={`${rutaFicha(equipo)}/servicio`} className="mt-3">
          Abrir servicio
        </EnlaceBoton>
      </Acciones>
    ) : null
  }
  const siguiente = SIGUIENTE_ETAPA[servicio.etapa]
  return (
    <Acciones titulo={`Servicio N.º ${numeroOrden(servicio.numeroOrden)} en curso`}>
      <RecorridoServicio etapa={servicio.etapa} className="mt-3 mb-3 max-w-md" />
      {/* El cliente lee qué significa la etapa; los días que lleva son para organizar el trabajo del técnico. */}
      {esAdmin ? <p>{cuantoLleva(servicio.fecha)}.</p> : <p>{ETAPA_PARA_EL_CLIENTE[servicio.etapa]}</p>}
      <p className="text-secundario">Ingresó el {fecha(servicio.fecha)}.</p>
      <div className="mt-3 flex flex-wrap items-center gap-3">
        {esAdmin && siguiente && <EnlaceBoton a={`${rutaFicha(equipo)}/servicio/etapa`}>{siguiente.boton}</EnlaceBoton>}
        {esAdmin && (
          <EnlaceBoton variante="secundario" a={`${rutaFicha(equipo)}/servicios/${servicio.id}/evidencia`}>
            Agregar evidencia
          </EnlaceBoton>
        )}
        <a href={`#${anclaDeServicio(servicio.numeroOrden)}`} className="inline-flex min-h-11 items-center font-semibold underline underline-offset-4">
          Ver el servicio
        </a>
      </div>
    </Acciones>
  )
}

/** Un registro rechazado: por qué y, para el cliente, cómo seguir. */
function Rechazado({ equipo, esAdmin }: { equipo: Equipo; esAdmin: boolean }) {
  return (
    <Acciones titulo="Registro rechazado">
      <p className="text-sm text-secundario">{esAdmin ? 'Motivo' : 'Motivo del técnico'}</p>
      <p className="max-w-prose break-words whitespace-pre-line">{equipo.motivoRechazo}</p>
      {!esAdmin && (
        <>
          <p className="mt-3 text-secundario">Si el equipo sigue siendo tuyo, corrige lo que haga falta y regístralo otra vez.</p>
          <EnlaceBoton a="/equipos/nuevo" estado={{ copia: copiaParaElAlta(equipo) }} className="mt-3">
            Registrarlo de nuevo
          </EnlaceBoton>
        </>
      )}
    </Acciones>
  )
}

function QueLePasa({ equipo }: { equipo: Equipo }) {
  if (!equipo.queLePasa) return null
  return (
    <div className="mt-3 max-w-prose">
      <p className="text-sm text-secundario">Qué le pasa al equipo</p>
      <p className="break-words whitespace-pre-line">{equipo.queLePasa}</p>
    </div>
  )
}

function Acciones({ titulo, children }: { titulo: string; children: ReactNode }) {
  return (
    <section aria-labelledby="acciones" className={`mt-6 p-4 ${TARJETA}`}>
      <h2 id="acciones" className="text-lg font-semibold">
        {titulo}
      </h2>
      <div className="mt-1">{children}</div>
    </section>
  )
}

/** Principal para el cliente. Para el técnico, lo principal es la etapa que sigue. */
function BotonPdf({ equipo, principal }: { equipo: Equipo; principal: boolean }) {
  const [descargando, setDescargando] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function descargar() {
    if (descargando) return
    setDescargando(true)
    setError(null)
    try {
      guardarArchivo(await descargarHistorialPdf(equipo), `historial-${equipo.codigoQr}.pdf`)
    } catch (fallo) {
      if (!(fallo instanceof SesionTerminada)) {
        setError(
          fallo instanceof ErrorSinConexion
            ? 'No se descargó el PDF porque no hubo respuesta del servidor. Revisa tu conexión y vuelve a intentarlo.'
            : 'No se descargó el PDF por una falla del sistema. Vuelve a intentarlo en un momento.',
        )
      }
    } finally {
      setDescargando(false)
    }
  }

  return (
    <div className="flex max-w-sm flex-col gap-2">
      <Boton variante={principal ? 'principal' : 'secundario'} ocupado={descargando} textoOcupado="Preparando el PDF…" onClick={() => void descargar()}>
        <Download aria-hidden className="size-5" />
        Descargar historial en PDF
      </Boton>
      <Aviso>{error}</Aviso>
    </div>
  )
}

/** La etiqueta y la foto ya tienen su propia superficie; los datos van en una tarjeta. */
function Seccion({ titulo, enTarjeta = false, children }: { titulo: string; enTarjeta?: boolean; children: ReactNode }) {
  return (
    <section aria-label={titulo} className={enTarjeta ? `p-4 sm:p-5 ${TARJETA}` : undefined}>
      <h2 className="text-xl font-semibold">{titulo}</h2>
      <div className="mt-3">{children}</div>
    </section>
  )
}

function Datos({ children }: { children: ReactNode }) {
  return <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-2">{children}</dl>
}

/** Un dato con su nombre. Los vacíos no se muestran: la ficha lista solo lo que se sabe del equipo. */
function Dato({ nombre, children, mono = false }: { nombre: string; children: ReactNode; mono?: boolean }) {
  if (children === null || children === undefined || children === '') return null
  return (
    <div className="min-w-0">
      <dt className="text-sm text-secundario">{nombre}</dt>
      <dd className={`break-words ${mono ? 'font-mono' : ''}`} translate={mono ? 'no' : undefined}>
        {children}
      </dd>
    </div>
  )
}

function DatosFicha({ ficha }: { ficha: FichaTecnica }) {
  return (
    <Datos>
      <Dato nombre="Procesador">{ficha.procesador}</Dato>
      <Dato nombre="RAM">{ficha.ramGb} GB</Dato>
      <Dato nombre="Almacenamiento">
        {ficha.almacenamientoGb} GB {NOMBRE_ALMACENAMIENTO[ficha.almacenamientoTipo]}
      </Dato>
      <Dato nombre="Sistema operativo">
        {ficha.sistemaOperativo} {ficha.versionSo}
      </Dato>
      <Dato nombre="Uso principal">{ficha.usoPrincipal}</Dato>
      <Dato nombre="Asignado a">{ficha.asignadoA}</Dato>
      <Dato nombre="Ubicación">{ficha.ubicacion}</Dato>
      <Dato nombre="Horario de uso">{ficha.horarioUso}</Dato>
      <Dato nombre="Placa base">{ficha.placaBase}</Dato>
      <Dato nombre="Gráfica">{ficha.grafica}</Dato>
      <Dato nombre="Fuente de poder">{ficha.fuente}</Dato>
      <Dato nombre="Red">{ficha.red}</Dato>
      <Dato nombre="Periféricos">{ficha.perifericos}</Dato>
      <Dato nombre="Software principal">{ficha.softwarePrincipal}</Dato>
      <Dato nombre="Antivirus">{ficha.antivirus}</Dato>
      <Dato nombre="Licencias al día">{ficha.licenciasAlDia === null ? null : siNo(ficha.licenciasAlDia)}</Dato>
      <Dato nombre="Estado físico">{ficha.estadoFisico ? NOMBRE_ESTADO_FISICO[ficha.estadoFisico] : null}</Dato>
      <Dato nombre="Fecha de compra">{ficha.fechaCompra ? dia(ficha.fechaCompra) : null}</Dato>
      <Dato nombre="Garantía hasta">{ficha.garantiaHasta ? dia(ficha.garantiaHasta) : null}</Dato>
    </Datos>
  )
}

const SIN_ETIQUETA: Record<Exclude<Equipo['estado'], 'activo'>, string> = {
  pendiente: 'La etiqueta aparece cuando el técnico revise y confirme el registro del equipo.',
  de_baja: 'El equipo está de baja: su etiqueta ya no se usa.',
  rechazado: 'El registro del equipo se rechazó, así que no tiene etiqueta.',
}

/** La etiqueta de activo (capa A): la dibuja la API en SVG y llega con el token, como cualquier archivo. */
function EtiquetaActivo({ equipo }: { equipo: Equipo }) {
  const archivo = useArchivo(equipo.estado === 'activo' ? rutaEtiqueta(equipo) : null)
  return (
    <Seccion titulo="Etiqueta de activo">
      {equipo.estado !== 'activo' ? (
        <p className="text-secundario">{SIN_ETIQUETA[equipo.estado]}</p>
      ) : (
        <ImagenProtegida
          archivo={archivo}
          alt={`Etiqueta de activo con el código QR de ${equipo.codigoQr}${equipo.serial ? ` y el serial ${equipo.serial}` : ''}.`}
          cargando="Cargando la etiqueta…"
          fallo="No se pudo cargar la etiqueta. Recarga la página para intentarlo de nuevo."
          className="w-full max-w-80"
        />
      )}
    </Seccion>
  )
}

function FotoEquipo({ equipo, esAdmin }: { equipo: Equipo; esAdmin: boolean }) {
  const archivo = useArchivo(equipo.tieneFoto ? rutaFoto(equipo) : null)
  const puedeSubir = esAdmin && equipo.estado !== 'pendiente' && equipo.estado !== 'rechazado' && equipo.ficha !== null
  return (
    <Seccion titulo="Foto">
      {equipo.tieneFoto ? (
        <ImagenProtegida
          archivo={archivo}
          alt={equipo.fotoBorrada ? 'La foto se borró porque tenía datos personales.' : `Foto del equipo ${equipo.marca} ${equipo.modelo}.`}
          cargando="Cargando la foto…"
          fallo="No se pudo cargar la foto. Recarga la página para intentarlo de nuevo."
          className="w-full max-w-80 rounded-md"
        />
      ) : (
        <p className="text-secundario">
          {esAdmin ? 'Este equipo todavía no tiene foto.' : 'El técnico todavía no ha subido una foto de este equipo.'}
        </p>
      )}
      {puedeSubir && (
        <EnlaceBoton variante="secundario" a={`${rutaFicha(equipo)}/foto`} className="mt-3">
          {equipo.tieneFoto ? 'Cambiar foto' : 'Agregar foto'}
        </EnlaceBoton>
      )}
    </Seccion>
  )
}
