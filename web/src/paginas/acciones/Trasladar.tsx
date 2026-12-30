// Trasladar un equipo a otra empresa (RF-20), solo del técnico. Nada de la empresa anterior pasa solo: a quién está asignado,
// dónde, para qué y a qué horas se usa, el código interno, las licencias y el antivirus empiezan vacíos. El diagnóstico propone la
// lista de componentes cambiados, con su tipo y su fecha y sin ningún texto escrito antes; el técnico la edita o la quita.
import { useNavigate } from 'react-router'
import { rutaEmpresas } from '../../api/administracion.ts'
import { pedir } from '../../api/cliente.ts'
import { rutaComponentesCambiados, rutaFicha, trasladar } from '../../api/equipos.ts'
import type { ComponenteCambiado, Empresa, Equipo, ListaPaginada } from '../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { Aviso } from '../../componentes/Aviso.tsx'
import { EnlaceBoton } from '../../componentes/Boton.tsx'
import { Campo } from '../../componentes/Campo.tsx'
import { Columnas } from '../../componentes/Columnas.tsx'
import { AreaTexto, Seleccion } from '../../componentes/Controles.tsx'
import { FormularioPorPasos } from '../../componentes/FormularioPorPasos.tsx'
import { conServicioAbierto, fecha, nombreCampo, numeroOrden } from '../../utilidades/formato.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { useFormulario } from '../../utilidades/useFormulario.ts'
import { usePasos } from '../../utilidades/usePasos.ts'
import { PasoFicha, PasoMasDatos } from './CamposDelEquipo.tsx'
import { CAMPOS_FICHA, CAMPOS_MAS_DATOS, datosDe, fichaDe, validarDatos, vigenciaDelEquipo, vistoDeDatos } from './datosDelEquipo.ts'
import { PaginaDeEquipo, type RecargarEquipo } from './PaginaDeEquipo.tsx'

function noTrasladable(equipo: Equipo): string | null {
  if (equipo.estado !== 'activo') return 'Solo se traslada un equipo activo.'
  if (!conServicioAbierto(equipo)) return null
  return `Este equipo tiene el servicio N.º ${numeroOrden(equipo.ultimoServicio!.numeroOrden)} sin entregar. Registra la entrega y después trasládalo.`
}

/** "RAM, 12 de marzo de 2026", una por línea y debajo de lo que escriba el técnico. */
function listaPropuesta(componentes: readonly ComponenteCambiado[]): string {
  if (componentes.length === 0) return ''
  const lineas = componentes.map(
    ({ campoFicha, clase, fecha: cuando }) => `- ${campoFicha ? nombreCampo(campoFicha) : clase === 'hardware' ? 'Hardware' : 'Software'}, ${fecha(cuando)}`,
  )
  return `\n\nComponentes cambiados:\n${lineas.join('\n')}`
}

const inicialDe = (equipo: Equipo, propuesta: string) => ({
  ...datosDe(equipo),
  codigoInterno: '',
  usoPrincipal: '',
  asignadoA: '',
  ubicacion: '',
  horarioUso: '',
  licenciasAlDia: '',
  antivirus: '',
  empresaId: '',
  motivo: '',
  diagnostico: propuesta,
})

type Valores = ReturnType<typeof inicialDe>

function textoObligatorio(valor: string, vacio: string, max: number): string | undefined {
  const largo = valor.trim().length
  if (largo === 0) return vacio
  return largo < 5 || largo > max ? `Debe tener entre 5 y ${max} caracteres.` : undefined
}

function validar(v: Valores, propuesta: string) {
  const { serial: _, ...datos } = validarDatos(v)
  return {
    ...datos,
    codigoInterno:
      v.serial || v.codigoInterno.trim() ? datos.codigoInterno : 'Este equipo no tiene serial: escribe el código que tendrá en la empresa nueva.',
    empresaId: v.empresaId ? undefined : 'Elige la empresa que recibe el equipo.',
    motivo: textoObligatorio(v.motivo, 'Escribe por qué se traslada.', 500),
    diagnostico:
      propuesta && v.diagnostico.trim() === propuesta.trim()
        ? 'Escribe también cómo se entrega el equipo: la lista de componentes no lo dice.'
        : textoObligatorio(v.diagnostico, 'Escribe cómo se entrega el equipo: es lo primero que verá la empresa nueva.', 4000),
  }
}

export function PaginaTrasladar() {
  return (
    <PaginaDeEquipo titulo="Trasladar a otra empresa" soloAdmin noDisponible={noTrasladable}>
      {(equipo, recargar) => <CargarTraslado equipo={equipo} recargar={recargar} />}
    </PaginaDeEquipo>
  )
}

function CargarTraslado({ equipo, recargar }: { equipo: Equipo; recargar: RecargarEquipo }) {
  const [empresas, reintentarEmpresas] = useConsulta<ListaPaginada<Empresa>>(rutaEmpresas())
  const [componentes, reintentarComponentes] = useConsulta<ComponenteCambiado[]>(rutaComponentesCambiados(equipo.id))
  if (empresas.estado === 'error') return <ErrorEnPagina error={empresas.error} alReintentar={reintentarEmpresas} />
  if (componentes.estado === 'error') return <ErrorEnPagina error={componentes.error} alReintentar={reintentarComponentes} />
  if (empresas.estado === 'cargando' || componentes.estado === 'cargando') return <CargaEnPagina texto="Cargando los datos del traslado" />

  const destinos = empresas.datos.elementos.filter((e) => e.activa && e.id !== equipo.empresaId)
  if (destinos.length === 0) {
    return (
      <div className="mt-6 space-y-4">
        <Aviso tipo="informacion">No hay otra empresa activa a la cual trasladarlo. Crea primero la que lo recibe.</Aviso>
        <EnlaceBoton a="/administracion/empresas/nueva">Crear empresa</EnlaceBoton>
      </div>
    )
  }
  return <FormularioTrasladar equipo={equipo} recargar={recargar} destinos={destinos} propuesta={listaPropuesta(componentes.datos)} />
}

interface Props {
  equipo: Equipo
  recargar: RecargarEquipo
  destinos: readonly Empresa[]
  propuesta: string
}

function FormularioTrasladar({ equipo, recargar, destinos, propuesta }: Props) {
  const navegar = useNavigate()
  const pasos = usePasos([['empresaId', 'motivo', 'codigoInterno'], CAMPOS_FICHA, CAMPOS_MAS_DATOS, ['diagnostico']])
  const formulario = useFormulario({
    borrador: `trasladar:${equipo.id}`,
    inicial: inicialDe(equipo, propuesta),
    vigencia: vigenciaDelEquipo(
      equipo,
      recargar,
      async (nuevo) => inicialDe(nuevo, listaPropuesta(await pedir<ComponenteCambiado[]>(rutaComponentesCambiados(nuevo.id)))),
      { describir: vistoDeDatos },
    ),
    validar: (v) => validar(v, propuesta),
    secciones: ['ficha'],
    alHallarErrores: pasos.alHallarErrores,
  })
  const c = formulario.campo
  const destino = destinos.find((e) => e.id === formulario.valores.empresaId)?.nombre

  async function enviar() {
    let hecho: Awaited<ReturnType<typeof trasladar>> | undefined
    const listo = await formulario.enviar(async (v, versionEquipo) => {
      hecho = await trasladar(equipo, {
        versionEquipo,
        empresaId: v.empresaId,
        motivo: v.motivo.trim(),
        diagnostico: v.diagnostico.trim(),
        codigoInterno: v.codigoInterno.trim() || null,
        ficha: fichaDe(v),
      })
    })
    if (!listo || !hecho) return
    const { id, empresaOrigenNombre, empresaDestinoNombre } = hecho
    navegar(rutaFicha(equipo), {
      state: { aviso: `Trasladaste el equipo a ${empresaDestinoNombre}. ${empresaOrigenNombre} ya no lo ve: entrégale el PDF con su historial.`, traslado: { id, empresaOrigenNombre } },
    })
  }

  return (
    <>
      <p className="mt-6 max-w-prose">
        {equipo.empresaNombre} deja de ver el equipo y la empresa nueva no recibe su historial. No se borra nada: tú lo sigues viendo todo.
      </p>
      <FormularioPorPasos
        formulario={formulario}
        pasos={pasos}
        titulos={['Empresa y motivo', 'Ficha técnica', 'Más datos', 'Cómo se entrega']}
        textoFinal="Trasladar equipo"
        textoOcupado="Trasladando…"
        cancelar={rutaFicha(equipo)}
        alTerminar={enviar}
      >
        {[
          <div key="empresa" className="space-y-6">
            <Aviso tipo="informacion">
              Si te falta anotar un trabajo que ya hiciste en este equipo, regístralo antes de trasladarlo. Después no podrás: la app no acepta
              servicios con fecha anterior al traslado.
            </Aviso>
            <Columnas>
              <Seleccion
                {...c('empresaId')}
                etiqueta="Empresa que recibe el equipo"
                vacia="Elige la empresa"
                opciones={destinos.map((e) => ({ valor: e.id, texto: e.nombre }))}
              />
              <Campo
                {...c('codigoInterno')}
                etiqueta="Código interno en la empresa nueva"
                pista={equipo.serial ? 'El anterior no pasa.' : 'Este equipo no tiene serial, así que lo necesita. El anterior no pasa.'}
                opcional={equipo.serial !== null}
                maxLength={100}
                autoComplete="off"
                spellCheck={false}
              />
            </Columnas>
            <AreaTexto {...c('motivo')} etiqueta="Motivo del traslado" pista="Solo lo ves tú." maxLength={500} rows={3} />
          </div>,
          <div key="ficha" className="space-y-6">
            <p className="max-w-prose">Revisa los componentes. Escribe para qué y quién lo usará en la empresa nueva: lo anterior no pasa.</p>
            <PasoFicha c={c} />
          </div>,
          <div key="mas" className="space-y-6">
            <p className="max-w-prose">
              Las licencias, el antivirus, la ubicación y el horario están vacíos a propósito: confírmalos para la empresa nueva. Quita del
              software lo que no se quede en el equipo.
            </p>
            <PasoMasDatos c={c} />
          </div>,
          <div key="diagnostico" className="space-y-6">
            <AreaTexto
              {...c('diagnostico')}
              etiqueta="Cómo se entrega el equipo"
              pista={`Lo lee la empresa nueva. No nombres a ${equipo.empresaNombre} ni a su gente.${propuesta ? ' La lista de componentes es una propuesta: edítala o quítala.' : ''}`}
              maxLength={4000}
              rows={10}
            />
            <Consecuencias equipo={equipo} destino={destino ?? 'La empresa nueva'} />
            <Aviso tipo="informacion">
              <strong>El traslado no se puede deshacer.</strong> Antes de seguir, comprueba que el equipo sí pasa a {destino ?? 'la empresa nueva'}.
            </Aviso>
          </div>,
        ]}
      </FormularioPorPasos>
    </>
  )
}

function Consecuencias({ equipo, destino }: { equipo: Equipo; destino: string }) {
  return (
    <section aria-labelledby="al-trasladarlo">
      <h3 id="al-trasladarlo" className="text-lg font-semibold">
        Al trasladarlo
      </h3>
      <ul className="mt-2 max-w-prose list-disc space-y-1 pl-5">
        <li>{equipo.empresaNombre} deja de verlo. Podrás descargar el PDF con su historial para entregárselo.</li>
        <li>{destino} ve la ficha, cómo llegó y lo que pase desde hoy.</li>
        {equipo.tieneFoto && <li>La foto no pasa: toma otra cuando esté en la empresa nueva.</li>}
        <li>
          {/* La etiqueta solo muestra el código interno si no hay serial. */}
          {equipo.serial
            ? 'La etiqueta pegada en el equipo sigue sirviendo.'
            : 'El QR de la etiqueta sigue sirviendo, pero imprímela de nuevo: muestra el código interno anterior.'}
        </li>
      </ul>
    </section>
  )
}
