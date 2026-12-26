// Las acciones que piden un solo texto: confirmar o rechazar un equipo pendiente, darlo de baja y abrir un servicio.
import { useNavigate } from 'react-router'
import { abrirServicio, confirmarEquipo, darDeBaja, rechazarEquipo, rutaFicha } from '../../api/equipos.ts'
import type { Equipo } from '../../api/tipos.ts'
import { AreaTexto } from '../../componentes/Controles.tsx'
import { Formulario } from '../../componentes/Formulario.tsx'
import { useUsuario } from '../../sesion/contexto.ts'
import { conServicioAbierto } from '../../utilidades/formato.ts'
import { useFormulario } from '../../utilidades/useFormulario.ts'
import { incompleto, vigenciaDelEquipo } from './datosDelEquipo.ts'
import { PaginaDeEquipo, type RecargarEquipo } from './PaginaDeEquipo.tsx'

interface Accion {
  titulo: string
  soloAdmin: boolean
  noDisponible: (equipo: Equipo, esAdmin: boolean) => string | null
  /** Lo que se explica antes del campo. */
  explicacion: (equipo: Equipo) => string
  campo: { nombre: 'motivo' | 'loQueBuscaCliente'; etiqueta: string; pista: string; min: number; max: number; vacio: string }
  delicada?: boolean
  /** Con qué empieza el campo, si ya se sabe algo. */
  propuesta?: (equipo: Equipo) => string | null
  enviar: (equipo: Equipo, texto: string, version: number) => Promise<unknown>
  /** Abrir un servicio solo agrega: no decide sobre lo que se vio. */
  sinVersion?: boolean
  textoEnviar: string
  textoOcupado: string
  /** El aviso que muestra la ficha al volver. */
  hecho: (equipo: Equipo) => string
}

function PaginaDeUnTexto({ accion }: { accion: Accion }) {
  const esAdmin = useUsuario().rol === 'admin'
  return (
    <PaginaDeEquipo titulo={accion.titulo} soloAdmin={accion.soloAdmin} noDisponible={(equipo) => accion.noDisponible(equipo, esAdmin)}>
      {(equipo, recargar) => <FormularioDeUnTexto accion={accion} equipo={equipo} recargar={recargar} />}
    </PaginaDeEquipo>
  )
}

function FormularioDeUnTexto({ accion, equipo, recargar }: { accion: Accion; equipo: Equipo; recargar: RecargarEquipo }) {
  const navegar = useNavigate()
  const { nombre, etiqueta, pista, min, max, vacio } = accion.campo
  const inicialDe = (de: Equipo): Record<string, string> => ({ [nombre]: accion.propuesta?.(de) ?? '' })
  const formulario = useFormulario({
    borrador: `${accion.titulo}:${equipo.id}`,
    inicial: inicialDe(equipo),
    vigencia: accion.sinVersion ? undefined : vigenciaDelEquipo(equipo, recargar, inicialDe),
    validar: (valores) => {
      const texto = (valores[nombre] ?? '').trim()
      if (!texto) return { [nombre]: vacio }
      if (texto.length < min || texto.length > max) return { [nombre]: `Debe tener entre ${min} y ${max} caracteres.` }
      return {}
    },
  })

  async function enviar() {
    const listo = await formulario.enviar((valores, version) => accion.enviar(equipo, (valores[nombre] ?? '').trim(), version).then(() => undefined))
    if (listo) navegar(rutaFicha(equipo), { state: { aviso: accion.hecho(equipo) } })
  }

  return (
    <>
      <p className="mt-6 max-w-prose">{accion.explicacion(equipo)}</p>
      <Formulario
        formulario={formulario}
        alEnviar={enviar}
        textoEnviar={accion.textoEnviar}
        textoOcupado={accion.textoOcupado}
        variante={accion.delicada ? 'delicada' : 'principal'}
        cancelar={rutaFicha(equipo)}
      >
        <AreaTexto {...formulario.campo(nombre)} etiqueta={etiqueta} pista={pista} maxLength={max} rows={5} />
      </Formulario>
    </>
  )
}

const LO_QUE_BUSCA = {
  nombre: 'loQueBuscaCliente',
  etiqueta: 'Lo que busca el cliente',
  pista: 'Con sus palabras: qué falla o qué necesita. Queda en la orden de servicio.',
  min: 5,
  max: 4000,
  vacio: 'Escribe lo que busca el cliente.',
} as const

const MOTIVO = {
  nombre: 'motivo',
  etiqueta: 'Motivo',
  pista: 'Queda en la línea de vida del equipo y lo ve el cliente.',
  min: 5,
  max: 500,
  vacio: 'Escribe el motivo.',
} as const

const noPendiente = (equipo: Equipo) =>
  equipo.estado === 'pendiente' ? null : 'Este equipo ya no está pendiente de revisión: alguien lo revisó antes.'

export function PaginaConfirmarEquipo() {
  return (
    <PaginaDeUnTexto
      accion={{
        titulo: 'Confirmar equipo',
        soloAdmin: true,
        noDisponible: (equipo) =>
          noPendiente(equipo) ??
          (incompleto(equipo) ? 'A este equipo le faltan datos. Vuelve a la ficha y usa "Completar los datos y confirmar".' : null),
        propuesta: (equipo) => equipo.queLePasa,
        explicacion: () =>
          'Al confirmarlo, el equipo queda activo y se abre su primer servicio en Ingreso. Revisa antes sus datos en la ficha; si el cliente escribió algo mal, usa "Ajustar los datos y confirmar".',
        campo: LO_QUE_BUSCA,
        enviar: confirmarEquipo,
        textoEnviar: 'Confirmar equipo',
        textoOcupado: 'Confirmando…',
        hecho: () => 'Confirmaste el equipo. Su primer servicio quedó abierto en Ingreso.',
      }}
    />
  )
}

export function PaginaRechazarEquipo() {
  return (
    <PaginaDeUnTexto
      accion={{
        titulo: 'Rechazar registro',
        soloAdmin: true,
        noDisponible: noPendiente,
        explicacion: () =>
          'El equipo queda rechazado: no se borra y el cliente ve el motivo en su línea de vida. Si fue un error de datos, mejor confírmalo y corrígelo.',
        campo: MOTIVO,
        enviar: rechazarEquipo,
        delicada: true,
        textoEnviar: 'Rechazar registro',
        textoOcupado: 'Rechazando…',
        hecho: () => 'Rechazaste el registro del equipo.',
      }}
    />
  )
}

/** Lo que lee el cliente si su equipo tiene un servicio abierto: la API tampoco se lo permite. */
export const BAJA_CON_SERVICIO =
  'El técnico está trabajando en este equipo. Habla con él para terminar el servicio o para que lo dé de baja.'

export function PaginaDarDeBaja() {
  return (
    <PaginaDeUnTexto
      accion={{
        titulo: 'Dar de baja',
        soloAdmin: false,
        noDisponible: (equipo, esAdmin) => {
          if (equipo.estado === 'de_baja') return 'Este equipo ya está de baja.'
          if (equipo.estado === 'rechazado') return 'Un equipo rechazado no se da de baja.'
          return !esAdmin && conServicioAbierto(equipo) ? BAJA_CON_SERVICIO : null
        },
        explicacion: (equipo) =>
          `El equipo no se borra: queda de baja con toda su línea de vida y se puede seguir consultando. Esto no se deshace desde la app.${
            conServicioAbierto(equipo) ? ' Tiene un servicio abierto: podrás terminarlo después, desde su ficha.' : ''
          }`,
        campo: MOTIVO,
        enviar: darDeBaja,
        delicada: true,
        textoEnviar: 'Dar de baja',
        textoOcupado: 'Dando de baja…',
        hecho: () => 'El equipo quedó de baja.',
      }}
    />
  )
}

export function PaginaAbrirServicio() {
  return (
    <PaginaDeUnTexto
      accion={{
        titulo: 'Abrir servicio',
        soloAdmin: true,
        noDisponible: (equipo) => (equipo.estado === 'activo' ? null : 'Solo se abre un servicio en un equipo activo.'),
        explicacion: () => 'El servicio empieza en Ingreso y recibe su número de orden.',
        campo: LO_QUE_BUSCA,
        sinVersion: true,
        enviar: (equipo, texto) => abrirServicio(equipo, texto),
        textoEnviar: 'Abrir servicio',
        textoOcupado: 'Abriendo…',
        hecho: () => 'Abriste el servicio en Ingreso. Ya puedes imprimir la orden para que el cliente la firme.',
      }}
    />
  )
}
