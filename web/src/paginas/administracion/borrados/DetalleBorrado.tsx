// Una solicitud de borrado: buscar el dato y tacharlo, borrar archivos, borrar la cuenta y cerrarla. Lo que se busca vive solo en
// la memoria de esta página.
import { useEffect, useState, type FormEvent } from 'react'
import { useParams } from 'react-router'
import { rutaUsuario } from '../../../api/administracion.ts'
import { pedir } from '../../../api/cliente.ts'
import { borrarCuenta, cerrarSolicitud, rutaSolicitud } from '../../../api/supresiones.ts'
import type { Constancia, CuentaCoincidente, SolicitudConConstancia, SolicitudDeBorrado, UsuarioAdministrado } from '../../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../../arranque/EnPagina.tsx'
import { Aviso } from '../../../componentes/Aviso.tsx'
import { Boton } from '../../../componentes/Boton.tsx'
import { Casilla } from '../../../componentes/Controles.tsx'
import { dia, fechaHora } from '../../../utilidades/formato.ts'
import { useConsulta } from '../../../utilidades/useConsulta.ts'
import { EncabezadoDetalle, Seccion } from '../comun.tsx'
import { mensajeDeFallo } from '../usuarios/comun.ts'
import { ArchivosDeUnEquipo } from './ArchivosDeUnEquipo.tsx'
import { BuscarYTachar } from './BuscarYTachar.tsx'
import { cuantos, estadoDe, LISTA, MEDIO, normalizar } from './comun.ts'
import { ConfirmarBorrado } from './ConfirmarBorrado.tsx'

export function PaginaBorrado() {
  const { solicitudId = '' } = useParams()
  const [consulta, reintentar] = useConsulta<SolicitudConConstancia>(rutaSolicitud(solicitudId))
  if (consulta.estado === 'cargando') return <CargaEnPagina texto="Cargando la solicitud" />
  if (consulta.estado === 'error') return <ErrorEnPagina error={consulta.error} alReintentar={reintentar} nivel={1} />
  return <DetalleBorrado key={solicitudId} inicial={consulta.datos} />
}

function DetalleBorrado({ inicial }: { inicial: SolicitudConConstancia }) {
  const [{ solicitud, constancia }, setDatos] = useState(inicial)
  const [aviso, setAviso] = useState<string | null>(null)
  // En cuántos textos sigue cada dato buscado, para avisarlo antes de cerrar. Solo en memoria, como la búsqueda.
  const [hallados, setHallados] = useState<ReadonlyMap<string, number>>(new Map())
  const [cuenta, setCuenta] = useState<CuentaCoincidente | null>(null)
  const abierta = solicitud.atendidaEn === null

  /** Después de cada borrado se vuelve a pedir la constancia, sin cerrar lo que se estaba buscando. */
  async function alBorrar(hecho: string) {
    setAviso(hecho)
    setDatos(await pedir<SolicitudConConstancia>(rutaSolicitud(solicitud.id)))
  }

  return (
    <>
      <EncabezadoDetalle volver={LISTA} textoVolver="Borrado de datos" titulo={`Solicitud del ${dia(solicitud.solicitadaEn)}`}>
        {estadoDe(solicitud)}.
      </EncabezadoDetalle>
      <div className="mt-6 empty:hidden">
        <Aviso tipo="informacion">{aviso}</Aviso>
      </div>

      <Seccion titulo="Solicitud">
        <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-2">
          <Dato nombre="Cómo llegó">{MEDIO[solicitud.medio]}</Dato>
          <Dato nombre="Día en que llegó">{dia(solicitud.solicitadaEn)}</Dato>
        </dl>
      </Seccion>

      {abierta && (
        <>
          <Seccion titulo="Buscar en los textos">
            <BuscarYTachar
              solicitudId={solicitud.id}
              alBorrar={alBorrar}
              alHallar={(dato, quedan) => setHallados((antes) => new Map(antes).set(dato, quedan))}
              cuenta={solicitud.cuentaBorrada ? null : cuenta}
              alElegirCuenta={solicitud.usuarioId ? null : setCuenta}
            />
          </Seccion>
          <Seccion titulo="Revisar fotos y archivos">
            <ArchivosDeUnEquipo solicitudId={solicitud.id} alBorrar={alBorrar} />
          </Seccion>
          <Seccion titulo="Cuenta de la persona">
            <CuentaDeLaPersona solicitud={solicitud} elegida={cuenta} alCargar={setCuenta} hallados={hallados} alBorrar={alBorrar} />
          </Seccion>
        </>
      )}

      <Seccion titulo="Constancia">
        <ListaConstancia constancia={constancia} abierta={abierta} />
      </Seccion>
      {abierta && (
        <Seccion titulo="Cerrar la solicitud">
          <Cerrar
            solicitud={solicitud}
            pendientes={[...hallados].filter(([, quedan]) => quedan > 0).map(([dato, quedan]) => ({ dato, quedan }))}
            alCerrar={() => alBorrar('Cerraste la solicitud. La constancia se conserva.')} />
        </Seccion>
      )}
    </>
  )
}

/** Un dato ya guardado: se lee, no se edita. */
function Dato({ nombre, children }: { nombre: string; children: string }) {
  return (
    <div>
      <dt className="text-sm text-secundario">{nombre}</dt>
      <dd>{children}</dd>
    </div>
  )
}

interface PropsCuenta {
  solicitud: SolicitudDeBorrado
  /** La que se eligió en la búsqueda, si la solicitud no tenía una. */
  elegida: CuentaCoincidente | null
  /** Con la cuenta de la solicitud ya cargada: su nombre y su correo se sugieren en la búsqueda. */
  alCargar: (cuenta: CuentaCoincidente) => void
  hallados: ReadonlyMap<string, number>
  alBorrar: (hecho: string) => Promise<void>
}

function CuentaDeLaPersona({ solicitud, elegida, alCargar, ...resto }: PropsCuenta) {
  if (solicitud.cuentaBorrada) return <p className="text-secundario">Sus datos ya se borraron y no puede entrar.</p>
  if (solicitud.usuarioId) return <CuentaRegistrada id={solicitud.usuarioId} solicitudId={solicitud.id} alCargar={alCargar} {...resto} />
  if (elegida) return <BorrarLaCuenta cuenta={elegida} solicitudId={solicitud.id} {...resto} />
  return <p className="text-secundario">Esta solicitud no tiene una cuenta. Si al buscar aparece la suya, elígela ahí.</p>
}

type PropsBorrarCuenta = Omit<PropsCuenta, 'solicitud' | 'elegida' | 'alCargar'> & { solicitudId: string }

function CuentaRegistrada({ id, alCargar, ...resto }: PropsBorrarCuenta & Pick<PropsCuenta, 'alCargar'> & { id: string }) {
  const [consulta, reintentar] = useConsulta<UsuarioAdministrado>(rutaUsuario(id))
  const cuenta = consulta.estado === 'lista' ? consulta.datos : null
  useEffect(() => {
    if (cuenta) alCargar(cuenta)
  }, [cuenta, alCargar])
  if (consulta.estado === 'cargando') return <CargaEnPagina texto="Cargando la cuenta" />
  if (consulta.estado === 'error') return <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
  return <BorrarLaCuenta cuenta={consulta.datos} {...resto} />
}

function BorrarLaCuenta({ cuenta, solicitudId, hallados, alBorrar }: PropsBorrarCuenta & { cuenta: CuentaCoincidente }) {
  return (
    <>
      <p>
        <span className="font-semibold">{cuenta.nombre}</span>, <span className="break-all">{cuenta.correo}</span>
      </p>
      <ul className="mt-2 list-disc space-y-1 pl-5 text-secundario">
        <li>Se borran su nombre, su correo y su contraseña, y se cierran sus sesiones. No podrá volver a entrar.</li>
        <li>Lo que registró sigue en el historial, a nombre de «Persona eliminada».</li>
        <li>Se conserva la fecha en que autorizó el aviso, sin su nombre.</li>
      </ul>
      <BuscarAntes cuenta={cuenta} hallados={hallados} />
      <ConfirmarBorrado
        id="confirmar-cuenta"
        boton="Borrar la cuenta"
        accion="borró la cuenta"
        alConfirmar={async () => {
          await borrarCuenta(solicitudId, cuenta.id)
          await alBorrar('Borraste los datos de la cuenta.')
        }}
      >
        Entiendo que borrar esta cuenta no se puede deshacer.
      </ConfirmarBorrado>
    </>
  )
}

/** Con la cuenta borrada ya no se ven su nombre ni su correo, que son lo que hay que buscar. Es un consejo: no impide borrarla. */
function BuscarAntes({ cuenta, hallados }: { cuenta: CuentaCoincidente; hallados: ReadonlyMap<string, number> }) {
  const quedan = new Map([...hallados].map(([dato, n]) => [normalizar(dato), n]))
  const datos = [cuenta.nombre, cuenta.correo]
  const sinBuscar = datos.filter((dato) => !quedan.has(normalizar(dato)))
  const siguen = datos.filter((dato) => (quedan.get(normalizar(dato)) ?? 0) > 0)
  if (sinBuscar.length + siguen.length === 0) return null
  return (
    <div className="mt-4">
      <Aviso tipo="informacion">
        <p className="font-semibold">Antes de borrar la cuenta, busca en los textos</p>
        <p className="mt-1">Después ya no verás su nombre ni su correo, y los necesitas para encontrar dónde están escritos.</p>
        {sinBuscar.length > 0 && <p className="mt-1 break-words">Falta buscar: {sinBuscar.map((dato) => `«${dato}»`).join(' y ')}.</p>}
        {siguen.map((dato) => (
          <p key={dato} className="mt-1 break-words">
            «{dato}» sigue en {cuantos(quedan.get(normalizar(dato))!, 'texto', 'textos')}.
          </p>
        ))}
        <Boton variante="secundario" className="mt-3" onClick={() => document.getElementById('dato')?.focus()}>
          Ir a la búsqueda
        </Boton>
      </Aviso>
    </div>
  )
}

function ListaConstancia({ constancia, abierta }: { constancia: Constancia[]; abierta: boolean }) {
  if (constancia.length === 0) {
    return <p className="text-secundario">{abierta ? 'Todavía no se ha borrado nada con esta solicitud.' : 'Se cerró sin borrar nada.'}</p>
  }
  return (
    <>
      <p className="text-secundario">{cuantos(constancia.length, 'dato borrado', 'datos borrados')}. Dice dónde estaba cada uno, nunca qué decía.</p>
      <ul className="mt-3 space-y-3">
        {constancia.map((c, i) => (
          <li key={i} className="border-l-2 border-borde pl-3">
            <p className="font-semibold">{c.lugar}</p>
            <p className="text-sm text-secundario">
              <time dateTime={c.fecha}>{fechaHora(c.fecha)}</time>. Lo borró {c.autorNombre}.
            </p>
            <p className="font-mono text-xs break-all text-secundario">Registro {c.registroId}</p>
          </li>
        ))}
      </ul>
    </>
  )
}

interface PropsCerrar {
  solicitud: SolicitudDeBorrado
  /** Los datos que se buscaron y siguen en algún texto, con cuántos. */
  pendientes: { dato: string; quedan: number }[]
  alCerrar: () => Promise<void>
}

function Cerrar({ solicitud, pendientes, alCerrar }: PropsCerrar) {
  const [marcada, setMarcada] = useState(false)
  // El aviso sale al intentar cerrarla: antes de empezar a buscar no diría nada útil.
  const [avisado, setAvisado] = useState(false)
  const [falta, setFalta] = useState(false)
  const [ocupado, setOcupado] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const sinBorrar = solicitud.borrados === 0
  const algoQueda = sinBorrar || pendientes.length > 0
  const avisa = algoQueda && avisado

  async function cerrar(evento: FormEvent) {
    evento.preventDefault()
    if (ocupado) return
    if (algoQueda && !marcada) {
      setFalta(avisado)
      setAvisado(true)
      setTimeout(() => document.getElementById('confirmar-cierre')?.focus(), 0)
      return
    }
    setOcupado(true)
    setError(null)
    try {
      await cerrarSolicitud(solicitud.id, sinBorrar)
      await alCerrar()
    } catch (fallo) {
      setError(mensajeDeFallo(fallo, 'cerró la solicitud'))
      setOcupado(false)
    }
  }

  return (
    <form noValidate onSubmit={(evento) => void cerrar(evento)}>
      <p className="text-secundario">Cuando ya no quede nada por borrar. Después no se puede reabrir; si falta algo, registras otra.</p>
      <p className="mt-2 text-secundario">
        Fuera de la app quedan los PDF que ya entregaste, las órdenes firmadas en papel y las copias de seguridad: revísalos aparte.
      </p>
      <div className="mt-4 space-y-3 empty:hidden">
        <Aviso>
          {avisa && (
            <>
              {sinBorrar && <p className="font-semibold">Con esta solicitud no has borrado nada.</p>}
              {pendientes.map(({ dato, quedan }) => (
                <p key={dato} className="break-words">
                  «{dato}» sigue en {cuantos(quedan, 'texto que no marcaste', 'textos que no marcaste')}.
                </p>
              ))}
            </>
          )}
        </Aviso>
        {avisa && (
          <Casilla
            id="confirmar-cierre"
            marcada={marcada}
            alCambiar={(valor) => {
              setMarcada(valor)
              setFalta(false)
            }}
            error={falta && !marcada ? 'Marca la casilla para cerrarla así.' : undefined}
          >
            {sinBorrar ? 'Revisé y quiero cerrarla sin borrar nada.' : 'Revisé esos textos y no hablan de esta persona.'}
          </Casilla>
        )}
      </div>
      <Boton type="submit" variante="secundario" className="mt-4" ocupado={ocupado} textoOcupado="Cerrando…">
        Cerrar la solicitud
      </Boton>
      <div className="mt-3 empty:hidden">
        <Aviso>{error}</Aviso>
      </div>
    </form>
  )
}
