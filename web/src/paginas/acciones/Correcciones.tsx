// Correcciones (RF-13), solo del técnico. Lo registrado no se edita: una corrección envía el contenido completo como
// debe quedar y un motivo, y la API guarda la versión anterior y la nueva de lo que cambia. Antes de enviar, el paso
// "Revisa la corrección" muestra solo lo que cambia, resaltado; si nada cambia, no se avanza. Lo que cambia se dice contra
// `formulario.partida`: los datos con los que empezó lo escrito, o los nuevos si alguien los cambió entre tanto.
// También aquí: ajustar los datos de un equipo pendiente al confirmarlo, que no deja una corrección en su línea de vida.
import { useEffect, useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { pedir } from '../../api/cliente.ts'
import { buscarEvento, confirmarConAjustes, corregir, rutaFicha, rutaServicio } from '../../api/equipos.ts'
import type { CambioComponente, Equipo, Etapa, EventoHistorial, Servicio } from '../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { Aviso } from '../../componentes/Aviso.tsx'
import { Campo } from '../../componentes/Campo.tsx'
import { CampoFechaHora } from '../../componentes/CampoFechaHora.tsx'
import { Columnas } from '../../componentes/Columnas.tsx'
import { AreaTexto } from '../../componentes/Controles.tsx'
import { FormularioPorPasos } from '../../componentes/FormularioPorPasos.tsx'
import { errorDeFecha, esFecha, hoyEnColombia, separarHora } from '../../utilidades/fechas.ts'
import { aHoraColombia, desdeHoraColombia, ETAPAS, NOMBRE_ETAPA, numeroOrden } from '../../utilidades/formato.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { useFormulario, type Errores, type PropsDeCampo } from '../../utilidades/useFormulario.ts'
import { usePasos } from '../../utilidades/usePasos.ts'
import { ListaDeCambios, PasoFicha, PasoIdentificacion, PasoMasDatos } from './CamposDelEquipo.tsx'
import {
  CAMPOS_FICHA,
  CAMPOS_IDENTIFICACION,
  CAMPOS_MAS_DATOS,
  cambiosDelEquipo,
  camposCambiados,
  datosDe,
  fichaDe,
  identificacionDe,
  validarDatos,
  vigenciaDelEquipo,
  vistoDe,
  vistoDeDatos,
  type CampoCambiado,
} from './datosDelEquipo.ts'
import { PaginaDeEquipo, type RecargarEquipo } from './PaginaDeEquipo.tsx'
import { usePeriodoAnterior } from './periodoAnterior.ts'

const LARGO = 4000
const NADA_CAMBIA = 'No cambiaste nada. Corrige al menos un dato, o cancela si todo estaba bien.'
const CORREGIDO = 'Guardaste la corrección. El cliente ve el motivo y lo que cambió.'

const corregidoDeAntes = (empresa: string) => `Guardaste la corrección. Solo la ves tú: ${empresa} ya no ve el equipo y su PDF no la incluye.`

/** Antes de corregir algo de cuando el equipo era de otra empresa. Si no se pudo saber, lo dice: callar parecería que no pasa nada. */
function AvisoDePeriodoAnterior({ sinSaber, anterior }: ReturnType<typeof usePeriodoAnterior>) {
  return (
    <div className="mt-4">
      <Aviso tipo="informacion">
        {anterior && `Este registro es de cuando el equipo era de ${anterior}. El PDF para esa empresa no incluirá la corrección: queda como estaba el día del traslado.`}
        {sinSaber && 'No se pudo comprobar de qué empresa era el equipo entonces. Si era de otra, el PDF para esa empresa no incluirá la corrección.'}
      </Aviso>
    </div>
  )
}

function errorDeMotivo(motivo: string, anterior: string | null = null): string | undefined {
  const texto = motivo.trim()
  if (!texto) return anterior ? 'Escribe por qué corriges.' : 'Escribe por qué corriges: el cliente lo ve en la línea de vida.'
  if (texto.length < 5 || texto.length > 500) return 'Debe tener entre 5 y 500 caracteres.'
  return undefined
}

function textoObligatorio(valor: string, vacio: string): string | undefined {
  const texto = valor.trim()
  if (!texto) return vacio
  if (texto.length < 5 || texto.length > LARGO) return `Debe tener entre 5 y ${LARGO} caracteres.`
  return undefined
}

/** El último paso de toda corrección: lo que cambia, resaltado, y el motivo. */
function Revision({ cambios, motivo, anterior = null }: { cambios: CampoCambiado[]; motivo: PropsDeCampo; anterior?: string | null }) {
  return (
    <>
      {cambios.length > 0 ? (
        <ListaDeCambios titulo="Lo que cambia" cambios={cambios} />
      ) : (
        <Aviso tipo="informacion">{NADA_CAMBIA}</Aviso>
      )}
      <AreaTexto
        {...motivo}
        etiqueta="Motivo de la corrección"
        pista={anterior ? 'Por qué corriges. Solo lo ves tú.' : 'Por qué corriges. El cliente lo ve junto a lo que cambió.'}
        maxLength={500}
        rows={3}
      />
    </>
  )
}

const noCorregible = (equipo: Equipo) =>
  equipo.estado === 'pendiente'
    ? 'Un equipo pendiente no se corrige: ajusta sus datos al confirmarlo.'
    : equipo.estado === 'rechazado'
      ? 'Un equipo rechazado no se corrige.'
      : null

// ---- Datos del equipo ----

export function PaginaCorregirEquipo() {
  return (
    <PaginaDeEquipo titulo="Corregir datos del equipo" soloAdmin noDisponible={noCorregible}>
      {(equipo, recargar) => <FormularioCorregirEquipo equipo={equipo} recargar={recargar} />}
    </PaginaDeEquipo>
  )
}

interface PropsDeEquipo {
  equipo: Equipo
  recargar: RecargarEquipo
}

function FormularioCorregirEquipo({ equipo, recargar }: PropsDeEquipo) {
  const navegar = useNavigate()
  // Un equipo registrado antes de la ficha técnica solo corrige su identificación.
  const conFicha = equipo.ficha !== null
  const pasos = usePasos(
    conFicha ? [CAMPOS_IDENTIFICACION, CAMPOS_FICHA, CAMPOS_MAS_DATOS, ['motivo']] : [CAMPOS_IDENTIFICACION, ['motivo']],
  )
  const formulario = useFormulario({
    borrador: `corregir-equipo:${equipo.id}`,
    inicial: { ...datosDe(equipo), motivo: '' },
    vigencia: vigenciaDelEquipo(equipo, recargar, (nuevo) => ({ ...datosDe(nuevo), motivo: '' }), { describir: vistoDeDatos }),
    validar: (v) => ({ ...validarDatos(v, conFicha), motivo: errorDeMotivo(v.motivo) }),
    secciones: ['equipo', 'identificacion', 'ficha'],
    alHallarErrores: pasos.alHallarErrores,
  })
  const cambios = cambiosDelEquipo(formulario.partida, formulario.valores, conFicha)
  const c = formulario.campo

  async function enviar() {
    const listo = await formulario.enviar(async (v, versionEquipo) => {
      await corregir(equipo, {
        versionEquipo,
        motivo: v.motivo.trim(),
        equipo: {
          identificacion: cambios.identificacion.length > 0 ? identificacionDe(v) : null,
          ficha: cambios.ficha.length > 0 ? fichaDe(v) : null,
        },
      })
    })
    if (listo) navegar(rutaFicha(equipo), { state: { aviso: CORREGIDO } })
  }

  return (
    <>
      <p className="mt-6 max-w-prose">
        Cambia solo lo que estaba mal. Lo anterior no se borra: queda en la línea de vida con el motivo.
        {!conFicha && ' Este equipo se registró antes de la ficha técnica: aquí solo se corrige su identificación.'}
      </p>
      <FormularioPorPasos
        formulario={formulario}
        pasos={pasos}
        titulos={conFicha ? ['Identificación', 'Ficha técnica', 'Más datos', 'Revisa la corrección'] : ['Identificación', 'Revisa la corrección']}
        textoFinal="Guardar corrección"
        textoOcupado="Guardando…"
        cancelar={rutaFicha(equipo)}
        alAvanzar={(paso) => (paso >= pasos.total - 2 && cambios.todos.length === 0 ? NADA_CAMBIA : null)}
        alTerminar={enviar}
      >
        {[
          <PasoIdentificacion key="identificacion" c={c} />,
          ...(conFicha ? [<PasoFicha key="ficha" c={c} />, <PasoMasDatos key="mas" c={c} />] : []),
          <Revision key="revision" cambios={cambios.todos} motivo={c('motivo')} />,
        ]}
      </FormularioPorPasos>
    </>
  )
}

// ---- Ajustar y confirmar un pendiente ----

export function PaginaAjustarYConfirmar() {
  return (
    <PaginaDeEquipo
      titulo="Revisar y confirmar"
      soloAdmin
      noDisponible={(equipo) =>
        equipo.estado === 'pendiente' ? null : 'Este equipo ya no está pendiente de revisión: alguien lo revisó antes.'
      }
    >
      {(equipo, recargar) => <FormularioAjustarYConfirmar equipo={equipo} recargar={recargar} />}
    </PaginaDeEquipo>
  )
}

function FormularioAjustarYConfirmar({ equipo, recargar }: PropsDeEquipo) {
  const navegar = useNavigate()
  const conFicha = equipo.ficha !== null
  const inicialDe = (de: Equipo) => ({ ...datosDe(de), loQueBuscaCliente: de.queLePasa ?? '' })
  const pasos = usePasos([CAMPOS_IDENTIFICACION, CAMPOS_FICHA, CAMPOS_MAS_DATOS, ['loQueBuscaCliente']])
  const formulario = useFormulario({
    borrador: `ajustar-y-confirmar:${equipo.id}`,
    inicial: inicialDe(equipo),
    vigencia: vigenciaDelEquipo(equipo, recargar, inicialDe, { describir: vistoDeDatos }),
    validar: (v) => ({
      ...validarDatos(v),
      loQueBuscaCliente: textoObligatorio(v.loQueBuscaCliente, 'Escribe lo que busca el cliente: abre el primer servicio del equipo.'),
    }),
    secciones: ['identificacion', 'ficha'],
    alHallarErrores: pasos.alHallarErrores,
  })
  const cambios = cambiosDelEquipo(formulario.partida, formulario.valores, conFicha)
  const c = formulario.campo

  async function enviar() {
    const listo = await formulario.enviar(async (v, versionEquipo) => {
      await confirmarConAjustes(equipo, {
        versionEquipo,
        loQueBuscaCliente: v.loQueBuscaCliente.trim(),
        ...(cambios.identificacion.length > 0 ? { identificacion: identificacionDe(v) } : {}),
        // Sin ficha previa, la confirmación la crea completa.
        ...(cambios.ficha.length > 0 || !conFicha ? { ficha: fichaDe(v) } : {}),
      })
    })
    if (listo) {
      navegar(rutaFicha(equipo), {
        state: {
          aviso: `${
            !conFicha
              ? 'Completaste los datos y confirmaste el equipo.'
              : cambios.todos.length > 0
                ? 'Ajustaste los datos y confirmaste el equipo.'
                : 'Confirmaste el equipo.'
          } Su primer servicio quedó abierto en Ingreso.`,
        },
      })
    }
  }

  return (
    <>
      <p className="mt-6 max-w-prose">
        {conFicha
          ? 'Corrige lo que el cliente escribió mal antes de activar el equipo.'
          : 'El cliente registró lo que sabe. Revisa la identificación y completa la ficha técnica con el equipo a la vista.'}{' '}
        Al confirmarlo se abre su primer servicio en Ingreso.
      </p>
      <FormularioPorPasos
        formulario={formulario}
        pasos={pasos}
        titulos={['Identificación', 'Ficha técnica', 'Más datos', 'Confirmar']}
        textoFinal="Confirmar equipo"
        textoOcupado="Confirmando…"
        cancelar={rutaFicha(equipo)}
        alTerminar={enviar}
      >
        <PasoIdentificacion c={c} />
        <PasoFicha c={c} />
        <PasoMasDatos c={c} />
        <>
          {cambios.todos.length > 0 ? (
            <ListaDeCambios titulo="Lo que ajustas" cambios={cambios.todos} />
          ) : (
            <p className="text-secundario">
              {conFicha
                ? 'No ajustaste ningún dato: el equipo queda como lo registró el cliente.'
                : 'La identificación queda como la registró el cliente, con la ficha que completaste.'}
            </p>
          )}
          <AreaTexto
            {...c('loQueBuscaCliente')}
            etiqueta="Lo que busca el cliente"
            pista={
              equipo.queLePasa
                ? 'Es lo que contó el cliente al registrarlo. Ajústalo si hace falta: queda en la orden de servicio.'
                : 'Con sus palabras: qué falla o qué necesita. Queda en la orden de servicio.'
            }
            maxLength={LARGO}
            rows={5}
          />
        </>
      </FormularioPorPasos>
    </>
  )
}

// ---- Una etapa de un servicio ----

const POR_QUE = 'Por qué se hizo'

/** Los textos de cada etapa, con su nombre en el cuerpo de la API y en el formulario. */
const TEXTOS_DE_ETAPA: Record<Etapa, { campo: 'loQueBuscaCliente' | 'diagnostico' | 'solucionPropuesta' | 'loQueSeHizo' | 'motivo'; etiqueta: string }[]> = {
  ingreso: [{ campo: 'loQueBuscaCliente', etiqueta: 'Lo que busca el cliente' }],
  diagnostico: [
    { campo: 'diagnostico', etiqueta: 'Diagnóstico' },
    { campo: 'solucionPropuesta', etiqueta: 'Solución propuesta' },
  ],
  tratamiento: [
    { campo: 'loQueSeHizo', etiqueta: 'Lo que se hizo' },
    { campo: 'motivo', etiqueta: POR_QUE },
  ],
  entrega: [],
}

const esEtapa = (texto: string): texto is Etapa => (ETAPAS as readonly string[]).includes(texto)

export function PaginaCorregirEtapa() {
  const { etapa = '' } = useParams()
  return (
    <PaginaDeEquipo titulo={esEtapa(etapa) ? `Corregir ${NOMBRE_ETAPA[etapa]}` : 'Corregir etapa'} soloAdmin noDisponible={noCorregible}>
      {(equipo, recargar) => <CargarServicio equipo={equipo} recargar={recargar} />}
    </PaginaDeEquipo>
  )
}

function CargarServicio({ equipo, recargar }: PropsDeEquipo) {
  const { servicioId = '', etapa = '' } = useParams()
  const [consulta, reintentar] = useConsulta<Servicio>(rutaServicio(servicioId))
  if (consulta.estado === 'cargando') return <div className="mt-6"><CargaEnPagina texto="Cargando el servicio" /></div>
  if (consulta.estado === 'error') {
    return (
      <div className="mt-6">
        <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
      </div>
    )
  }
  const servicio = consulta.datos
  const registrada = esEtapa(etapa) ? servicio.etapas.find((e) => e.etapa === etapa) : undefined
  if (!registrada) {
    return (
      <div className="mt-6">
        <Aviso tipo="informacion">Esa etapa todavía no se ha registrado en el servicio: no hay nada que corregir.</Aviso>
      </div>
    )
  }
  return <FormularioCorregirEtapa equipo={equipo} recargar={recargar} servicio={servicio} etapa={registrada.etapa} />
}

/** El momento escrito, para la API; null si todavía no está completo. */
function momentoDe(valor: string): string | null {
  const [dia, hora] = separarHora(valor)
  return esFecha(dia) && hora ? desdeHoraColombia(valor) : null
}

function errorDeMomento(valor: string): string | undefined {
  const [dia, hora] = separarHora(valor)
  if (!dia || !hora) return 'Escribe la fecha y la hora de la etapa.'
  return errorDeFecha(dia) ?? (valor > aHoraColombia(new Date().toISOString()) ? 'La fecha no puede ser futura.' : undefined)
}

function textosDe(servicio: Servicio, etapa: Etapa) {
  const registrada = servicio.etapas.find((e) => e.etapa === etapa)!
  return {
    loQueBuscaCliente: servicio.loQueBuscaCliente,
    diagnostico: registrada.diagnostico ?? '',
    solucionPropuesta: registrada.solucionPropuesta ?? '',
    loQueSeHizo: registrada.loQueSeHizo ?? '',
    motivo: registrada.motivo ?? '',
    observacion: registrada.observacion ?? '',
    fecha: aHoraColombia(registrada.fecha),
  }
}

type TextosDeEtapa = ReturnType<typeof textosDe>

function FormularioCorregirEtapa({ equipo, recargar, servicio, etapa }: PropsDeEquipo & { servicio: Servicio; etapa: Etapa }) {
  const navegar = useNavigate()
  const textos = TEXTOS_DE_ETAPA[etapa]
  const periodo = usePeriodoAnterior(equipo, servicio.fecha)
  const inicialDe = (de: Servicio) => ({ ...textosDe(de, etapa), motivoCorreccion: '' })

  /** El contenido de la etapa como lo comparan las versiones: sus textos, la observación y la fecha. */
  const contenido = (datos: TextosDeEtapa) => ({
    ...Object.fromEntries(textos.map(({ campo }) => [campo, datos[campo].trim()])),
    observacion: datos.observacion.trim() || null,
    fecha: momentoDe(datos.fecha),
  })
  const pasos = usePasos([[...textos.map((t) => t.campo), 'observacion', 'fecha'], ['motivoCorreccion']])
  const formulario = useFormulario({
    borrador: `corregir-etapa:${servicio.id}:${etapa}`,
    inicial: inicialDe(servicio),
    vigencia: vigenciaDelEquipo(
      equipo,
      recargar,
      async () => inicialDe(await pedir<Servicio>(rutaServicio(servicio.id))),
      {
        describir: (v) => {
          const visto = vistoDe(contenido(v))
          return visto.motivo ? { ...visto, motivo: { ...visto.motivo, nombre: POR_QUE } } : visto
        },
      },
    ),
    validar: (v) => {
      const errores: Errores = {
        observacion: v.observacion.trim().length > LARGO ? `Debe tener como máximo ${LARGO} caracteres.` : undefined,
        fecha: errorDeMomento(v.fecha),
        motivoCorreccion: errorDeMotivo(v.motivoCorreccion, periodo.anterior),
      }
      for (const { campo, etiqueta } of textos) errores[campo] = textoObligatorio(v[campo], `Escribe ${etiqueta.toLowerCase()}.`)
      return errores
    },
    secciones: ['etapa'],
    alias: { Motivo: 'motivoCorreccion' },
    alHallarErrores: pasos.alHallarErrores,
  })
  const v = formulario.valores
  const c = formulario.campo

  const cambios = camposCambiados(contenido(formulario.partida), contenido(v)).map((cambio) =>
    cambio.clave === 'motivo' ? { ...cambio, nombre: POR_QUE } : cambio,
  )

  async function enviar() {
    const listo = await formulario.enviar(async (valores, versionEquipo) => {
      await corregir(equipo, {
        versionEquipo,
        motivo: valores.motivoCorreccion.trim(),
        etapa: {
          servicioId: servicio.id,
          etapa,
          ...Object.fromEntries(textos.map(({ campo }) => [campo, valores[campo].trim()])),
          observacion: valores.observacion.trim() || null,
          // Sin cambio de fecha se conserva la vigente.
          fecha: valores.fecha === formulario.partida.fecha ? null : momentoDe(valores.fecha),
        },
      })
    })
    if (listo) navegar(rutaFicha(equipo), { state: { aviso: periodo.anterior ? corregidoDeAntes(periodo.anterior) : CORREGIDO } })
  }

  return (
    <>
      <p className="mt-6 max-w-prose">
        Servicio N.º {numeroOrden(servicio.numeroOrden)}, etapa {NOMBRE_ETAPA[etapa]}. Escribe el texto completo como debe
        quedar; lo anterior queda en la línea de vida.
      </p>
      <AvisoDePeriodoAnterior {...periodo} />
      <FormularioPorPasos
        formulario={formulario}
        pasos={pasos}
        titulos={[NOMBRE_ETAPA[etapa], 'Revisa la corrección']}
        textoFinal="Guardar corrección"
        textoOcupado="Guardando…"
        cancelar={rutaFicha(equipo)}
        alAvanzar={() => (cambios.length === 0 ? NADA_CAMBIA : null)}
        alTerminar={enviar}
      >
        <>
          {textos.map(({ campo, etiqueta }) => (
            <AreaTexto key={campo} {...c(campo)} etiqueta={etiqueta} maxLength={LARGO} />
          ))}
          <AreaTexto
            {...c('observacion')}
            etiqueta="Observación"
            pista="Si la dejas vacía, se borra la que había."
            opcional
            maxLength={LARGO}
            rows={3}
          />
          <CampoFechaHora {...c('fecha')} pistaHora="Hora de Colombia." max={hoyEnColombia()} />
        </>
        <Revision cambios={cambios} motivo={c('motivoCorreccion')} anterior={periodo.anterior} />
      </FormularioPorPasos>
    </>
  )
}

// ---- Un cambio de componente ----

export function PaginaCorregirCambio() {
  return (
    <PaginaDeEquipo titulo="Corregir cambio de componente" soloAdmin noDisponible={noCorregible}>
      {(equipo, recargar) => <CargarCambio equipo={equipo} recargar={recargar} />}
    </PaginaDeEquipo>
  )
}

type Busqueda = { estado: 'cargando' } | { estado: 'lista'; evento: EventoHistorial | null } | { estado: 'error'; error: unknown }

function CargarCambio({ equipo, recargar }: PropsDeEquipo) {
  const { cambioId = '' } = useParams()
  const [busqueda, setBusqueda] = useState<{ clave: string; resultado: Busqueda } | null>(null)
  const [intento, setIntento] = useState(0)
  const clave = `${intento} ${cambioId}`

  useEffect(() => {
    const control = new AbortController()
    buscarEvento(equipo.id, cambioId, control.signal).then(
      (evento) => setBusqueda({ clave, resultado: { estado: 'lista', evento } }),
      (error: unknown) => {
        if (!control.signal.aborted) setBusqueda({ clave, resultado: { estado: 'error', error } })
      },
    )
    return () => control.abort()
  }, [equipo.id, cambioId, clave])

  const resultado: Busqueda = busqueda?.clave === clave ? busqueda.resultado : { estado: 'cargando' }
  if (resultado.estado === 'cargando') return <div className="mt-6"><CargaEnPagina texto="Buscando el cambio" /></div>
  if (resultado.estado === 'error') {
    return (
      <div className="mt-6">
        <ErrorEnPagina error={resultado.error} alReintentar={() => setIntento((n) => n + 1)} />
      </div>
    )
  }
  if (!resultado.evento?.cambio) {
    return (
      <div className="mt-6">
        <Aviso tipo="informacion">Ese cambio de componente no está en la línea de vida de este equipo.</Aviso>
      </div>
    )
  }
  return <FormularioCorregirCambio equipo={equipo} recargar={recargar} evento={resultado.evento} />
}

const textosDelCambio = ({ componente, antes, despues }: CambioComponente) => ({ componente, antes: antes ?? '', despues: despues ?? '', motivo: '' })

const NOMBRE_EN_CAMBIO: Record<string, string> = { componente: 'Componente', antes: 'Lo que había', despues: 'Lo que quedó' }

function FormularioCorregirCambio({ equipo, recargar, evento }: PropsDeEquipo & { evento: EventoHistorial }) {
  const navegar = useNavigate()
  const cambio = evento.cambio!
  const periodo = usePeriodoAnterior(equipo, evento.fecha)
  const contenido = (datos: Omit<ReturnType<typeof textosDelCambio>, 'motivo'>) => ({
    componente: datos.componente.trim(),
    antes: datos.antes.trim() || null,
    despues: datos.despues.trim() || null,
  })
  const pasos = usePasos([['componente', 'antes', 'despues'], ['motivo']])
  const formulario = useFormulario({
    borrador: `corregir-cambio:${evento.id}`,
    inicial: textosDelCambio(cambio),
    vigencia: vigenciaDelEquipo(
      equipo,
      recargar,
      // Un cambio registrado no se borra: siempre está.
      async () => textosDelCambio((await buscarEvento(equipo.id, evento.id))!.cambio!),
      {
        describir: (v) =>
          Object.fromEntries(Object.entries(vistoDe(contenido(v))).map(([clave, visto]) => [clave, { ...visto, nombre: NOMBRE_EN_CAMBIO[clave]! }])),
      },
    ),
    validar: (v) => {
      const componente = v.componente.trim()
      const sinNada = !v.antes.trim() && !v.despues.trim()
      return {
        componente: !componente
          ? 'Escribe qué componente cambió.'
          : componente.length < 2 || componente.length > 200
            ? 'Debe tener entre 2 y 200 caracteres.'
            : undefined,
        antes: sinNada ? 'Escribe lo que había, lo que quedó o los dos.' : v.antes.trim().length > 500 ? 'Debe tener como máximo 500 caracteres.' : undefined,
        despues: v.despues.trim().length > 500 ? 'Debe tener como máximo 500 caracteres.' : undefined,
        motivo: errorDeMotivo(v.motivo, periodo.anterior),
      }
    },
    secciones: ['cambio'],
    alHallarErrores: pasos.alHallarErrores,
  })
  const cambios = camposCambiados(contenido(formulario.partida), contenido(formulario.valores)).map((c) => ({
    ...c,
    nombre: NOMBRE_EN_CAMBIO[c.clave]!,
  }))
  const c = formulario.campo

  async function enviar() {
    const listo = await formulario.enviar(async (v, versionEquipo) => {
      await corregir(equipo, { versionEquipo, motivo: v.motivo.trim(), cambio: { cambioId: evento.id, ...contenido(v) } })
    })
    if (listo) navegar(rutaFicha(equipo), { state: { aviso: periodo.anterior ? corregidoDeAntes(periodo.anterior) : CORREGIDO } })
  }

  return (
    <>
      <p className="mt-6 max-w-prose">
        Cambio de {cambio.componente}
        {cambio.numeroOrden !== null && ` en el servicio N.º ${numeroOrden(cambio.numeroOrden)}`}. La clase, el dato de la ficha
        y los equipos relacionados no se corrigen.
      </p>
      <AvisoDePeriodoAnterior {...periodo} />
      <FormularioPorPasos
        formulario={formulario}
        pasos={pasos}
        titulos={['Cambio de componente', 'Revisa la corrección']}
        textoFinal="Guardar corrección"
        textoOcupado="Guardando…"
        cancelar={rutaFicha(equipo)}
        alAvanzar={() => (cambios.length === 0 ? NADA_CAMBIA : null)}
        alTerminar={enviar}
      >
        <>
          <Campo {...c('componente')} etiqueta="Componente" maxLength={200} />
          <Columnas>
            <Campo {...c('antes')} etiqueta="Lo que había" maxLength={500} />
            <Campo {...c('despues')} etiqueta="Lo que quedó" maxLength={500} />
          </Columnas>
        </>
        <Revision cambios={cambios} motivo={c('motivo')} anterior={periodo.anterior} />
      </FormularioPorPasos>
    </>
  )
}
