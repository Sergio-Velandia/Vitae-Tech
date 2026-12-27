// Una solicitud de borrado: buscar el dato y tacharlo, borrar archivos, borrar la cuenta y cerrarla. Lo que se busca vive solo en
// la memoria de esta página.
import { useState } from 'react'
import { useParams } from 'react-router'
import { rutaUsuario } from '../../../api/administracion.ts'
import { pedir } from '../../../api/cliente.ts'
import { borrarCuenta, cambiarMotivo, cerrarSolicitud, rutaSolicitud } from '../../../api/supresiones.ts'
import type { Constancia, CuentaCoincidente, SolicitudConConstancia, SolicitudDeBorrado, UsuarioAdministrado } from '../../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../../arranque/EnPagina.tsx'
import { Aviso } from '../../../componentes/Aviso.tsx'
import { Boton } from '../../../componentes/Boton.tsx'
import { AreaTexto } from '../../../componentes/Controles.tsx'
import { dia, fechaHora } from '../../../utilidades/formato.ts'
import { useConsulta } from '../../../utilidades/useConsulta.ts'
import { EncabezadoDetalle, Seccion } from '../comun.tsx'
import { mensajeDeFallo } from '../usuarios/comun.ts'
import { ArchivosDeUnEquipo } from './ArchivosDeUnEquipo.tsx'
import { BuscarYTachar } from './BuscarYTachar.tsx'
import { cuantos, errorDe, estadoDe, LISTA, validarMotivo } from './comun.ts'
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
  const [errorMotivo, setErrorMotivo] = useState<string | undefined>()
  const [cuenta, setCuenta] = useState<CuentaCoincidente | null>(null)
  const abierta = solicitud.atendidaEn === null

  /** Después de cada borrado se vuelve a pedir la constancia, sin cerrar lo que se estaba buscando. */
  async function alBorrar(hecho: string) {
    setAviso(hecho)
    setDatos(await pedir<SolicitudConConstancia>(rutaSolicitud(solicitud.id)))
  }

  function alRepetirMotivo(mensaje: string) {
    setErrorMotivo(mensaje)
    setTimeout(() => document.getElementById('motivo')?.focus(), 0)
  }

  return (
    <>
      <EncabezadoDetalle volver={LISTA} textoVolver="Borrado de datos" titulo={`Solicitud del ${dia(solicitud.solicitadaEn)}`}>
        {estadoDe(solicitud)}.
      </EncabezadoDetalle>
      <div className="mt-6 max-w-2xl empty:hidden">
        <Aviso tipo="informacion">{aviso}</Aviso>
      </div>

      <Seccion titulo="Motivo">
        {abierta ? (
          <Motivo
            key={solicitud.motivo}
            solicitud={solicitud}
            error={errorMotivo}
            alCambiar={async () => {
              setErrorMotivo(undefined)
              await alBorrar('Cambiaste el motivo.')
            }}
          />
        ) : (
          <p className="break-words">{solicitud.motivo}</p>
        )}
      </Seccion>

      {abierta && (
        <>
          <Seccion titulo="Buscar en los textos">
            <BuscarYTachar solicitudId={solicitud.id} alBorrar={alBorrar} alRepetirMotivo={alRepetirMotivo} alElegirCuenta={solicitud.usuarioId ? null : setCuenta} />
          </Seccion>
          <Seccion titulo="Revisar fotos y archivos">
            <ArchivosDeUnEquipo solicitudId={solicitud.id} alBorrar={alBorrar} />
          </Seccion>
          <Seccion titulo="Cuenta de la persona">
            <CuentaDeLaPersona solicitud={solicitud} elegida={cuenta} alBorrar={alBorrar} alRepetirMotivo={alRepetirMotivo} />
          </Seccion>
        </>
      )}

      <Seccion titulo="Constancia">
        <ListaConstancia constancia={constancia} />
      </Seccion>
      {abierta && (
        <Seccion titulo="Cerrar la solicitud">
          <Cerrar solicitud={solicitud} alCerrar={() => alBorrar('Cerraste la solicitud. La constancia se conserva.')} />
        </Seccion>
      )}
    </>
  )
}

function Motivo({ solicitud, error, alCambiar }: { solicitud: SolicitudDeBorrado; error: string | undefined; alCambiar: () => Promise<void> }) {
  const [valor, setValor] = useState(solicitud.motivo)
  const [propio, setPropio] = useState<string | undefined>()
  const [ocupado, setOcupado] = useState(false)
  const [fallo, setFallo] = useState<string | null>(null)

  async function guardar() {
    const invalido = validarMotivo(valor)
    setPropio(invalido)
    setFallo(null)
    if (invalido) return document.getElementById('motivo')?.focus()
    setOcupado(true)
    try {
      await cambiarMotivo(solicitud.id, valor.trim())
      await alCambiar()
    } catch (falla) {
      const deCampo = errorDe(falla, 'Motivo')
      setPropio(deCampo)
      if (!deCampo) setFallo(mensajeDeFallo(falla, 'cambió el motivo'))
    }
    setOcupado(false)
  }

  return (
    <form
      noValidate
      onSubmit={(evento) => {
        evento.preventDefault()
        void guardar()
      }}
      className="space-y-3"
    >
      <AreaTexto
        id="motivo"
        etiqueta="Por qué se borran"
        pista="Sin el nombre, el correo ni el teléfono de la persona: esto no se borra."
        valor={valor}
        alCambiar={setValor}
        error={propio ?? error}
        maxLength={500}
        rows={2}
      />
      <Aviso>{fallo}</Aviso>
      {(valor !== solicitud.motivo || error) && (
        <Boton type="submit" variante="secundario" ocupado={ocupado} textoOcupado="Guardando…">
          Guardar motivo
        </Boton>
      )}
    </form>
  )
}

interface PropsCuenta {
  solicitud: SolicitudDeBorrado
  /** La que se eligió en la búsqueda, si la solicitud no tenía una. */
  elegida: CuentaCoincidente | null
  alBorrar: (hecho: string) => Promise<void>
  alRepetirMotivo: (mensaje: string) => void
}

function CuentaDeLaPersona({ solicitud, elegida, alBorrar, alRepetirMotivo }: PropsCuenta) {
  if (solicitud.cuentaBorrada) return <p className="text-secundario">Sus datos ya se borraron y no puede entrar.</p>
  if (solicitud.usuarioId) return <CuentaRegistrada id={solicitud.usuarioId} solicitudId={solicitud.id} alBorrar={alBorrar} alRepetirMotivo={alRepetirMotivo} />
  if (elegida) return <BorrarLaCuenta cuenta={elegida} solicitudId={solicitud.id} alBorrar={alBorrar} alRepetirMotivo={alRepetirMotivo} />
  return <p className="text-secundario">Esta solicitud no tiene una cuenta. Si al buscar aparece la suya, elígela ahí.</p>
}

type PropsBorrarCuenta = Omit<PropsCuenta, 'solicitud' | 'elegida'> & { solicitudId: string }

function CuentaRegistrada({ id, ...resto }: PropsBorrarCuenta & { id: string }) {
  const [consulta, reintentar] = useConsulta<UsuarioAdministrado>(rutaUsuario(id))
  if (consulta.estado === 'cargando') return <CargaEnPagina texto="Cargando la cuenta" />
  if (consulta.estado === 'error') return <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
  return <BorrarLaCuenta cuenta={consulta.datos} {...resto} />
}

function BorrarLaCuenta({ cuenta, solicitudId, alBorrar, alRepetirMotivo }: PropsBorrarCuenta & { cuenta: CuentaCoincidente }) {
  return (
    <>
      <p>
        <span className="font-semibold">{cuenta.nombre}</span>, <span className="break-all">{cuenta.correo}</span>
      </p>
      <ul className="mt-2 list-disc space-y-1 pl-5 text-secundario">
        <li>Se borran su nombre, su correo y su contraseña, y se cierran sus sesiones. No podrá volver a entrar.</li>
        <li>Lo que registró sigue en el historial, a nombre de «Persona eliminada».</li>
        <li>Se conserva la fecha en que autorizó el aviso, sin su nombre.</li>
        <li>Si su nombre está escrito en algún texto, bórralo también con la búsqueda.</li>
      </ul>
      <ConfirmarBorrado
        id="confirmar-cuenta"
        boton="Borrar la cuenta"
        accion="borró la cuenta"
        alRepetirMotivo={alRepetirMotivo}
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

function ListaConstancia({ constancia }: { constancia: Constancia[] }) {
  if (constancia.length === 0) return <p className="text-secundario">Todavía no se ha borrado nada con esta solicitud.</p>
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

function Cerrar({ solicitud, alCerrar }: { solicitud: SolicitudDeBorrado; alCerrar: () => Promise<void> }) {
  const [ocupado, setOcupado] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function cerrar() {
    if (ocupado) return
    setOcupado(true)
    setError(null)
    try {
      await cerrarSolicitud(solicitud.id)
      await alCerrar()
    } catch (fallo) {
      setError(mensajeDeFallo(fallo, 'cerró la solicitud'))
      setOcupado(false)
    }
  }

  return (
    <>
      <p className="text-secundario">
        Cuando ya no quede nada por borrar. Después no se puede reabrir; si falta algo, registras otra.
        {solicitud.borrados === 0 && ' Con esta todavía no has borrado nada.'}
      </p>
      <p className="mt-2 text-secundario">
        Fuera de la app quedan los PDF que ya entregaste, las órdenes firmadas en papel y las copias de seguridad: revísalos aparte.
      </p>
      <Boton variante="secundario" className="mt-3" ocupado={ocupado} textoOcupado="Cerrando…" onClick={() => void cerrar()}>
        Cerrar la solicitud
      </Boton>
      <div className="mt-3 empty:hidden">
        <Aviso>{error}</Aviso>
      </div>
    </>
  )
}
