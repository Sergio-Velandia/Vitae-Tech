// Alta de un equipo con su ficha técnica, en tres pasos. El técnico lo registra activo (y puede abrir su primer
// servicio); el cliente lo registra pendiente hasta que el técnico lo revise (RF-07).
import { useNavigate } from 'react-router'
import { registrarEquipo, rutaFicha } from '../../api/equipos.ts'
import type { Empresa, ListaPaginada, Usuario } from '../../api/tipos.ts'
import { ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { Aviso } from '../../componentes/Aviso.tsx'
import { AreaTexto, Seleccion } from '../../componentes/Controles.tsx'
import { FormularioPorPasos } from '../../componentes/FormularioPorPasos.tsx'
import { TituloPagina } from '../../componentes/Marcos.tsx'
import { useUsuario } from '../../sesion/contexto.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { useFormulario, type Errores } from '../../utilidades/useFormulario.ts'
import { usePasos } from '../../utilidades/usePasos.ts'
import { useTitulo } from '../../utilidades/useTitulo.ts'
import { PasoFicha, PasoIdentificacion, PasoMasDatos } from './CamposDelEquipo.tsx'
import {
  CAMPOS_FICHA,
  CAMPOS_IDENTIFICACION,
  CAMPOS_MAS_DATOS,
  DATOS_VACIOS,
  fichaDe,
  identificacionDe,
  validarDatos,
} from './datosDelEquipo.ts'

const INICIAL = { ...DATOS_VACIOS, empresaId: '', loQueBuscaCliente: '' }

type Valores = typeof INICIAL

const TITULOS = ['Identificación', 'Ficha técnica', 'Más datos']
const CAMPOS_POR_PASO = [['empresaId', ...CAMPOS_IDENTIFICACION], CAMPOS_FICHA, [...CAMPOS_MAS_DATOS, 'loQueBuscaCliente']]

function validar(v: Valores, esAdmin: boolean): Errores {
  return {
    empresaId: v.empresaId ? undefined : 'Elige la empresa dueña del equipo.',
    ...validarDatos(v),
    loQueBuscaCliente:
      esAdmin && v.loQueBuscaCliente.trim() && (v.loQueBuscaCliente.trim().length < 5 || v.loQueBuscaCliente.trim().length > 4000)
        ? 'Debe tener entre 5 y 4000 caracteres.'
        : undefined,
  }
}

function cuerpo(v: Valores, esAdmin: boolean) {
  return {
    empresaId: v.empresaId,
    ...identificacionDe(v),
    ficha: fichaDe(v),
    ...(esAdmin && v.loQueBuscaCliente.trim() ? { loQueBuscaCliente: v.loQueBuscaCliente.trim() } : {}),
  }
}

export function PaginaRegistrarEquipo() {
  useTitulo('Registrar equipo')
  const usuario = useUsuario()
  return (
    <>
      <TituloPagina>Registrar equipo</TituloPagina>
      {usuario.rol === 'admin' ? (
        <EmpresasDelAdmin usuario={usuario} />
      ) : usuario.empresas.length === 0 ? (
        <div className="mt-6 max-w-2xl">
          <Aviso tipo="informacion">Tu cuenta todavía no tiene empresas. Pídele al técnico que te asigne la tuya.</Aviso>
        </div>
      ) : (
        <FormularioAlta usuario={usuario} empresas={usuario.empresas} />
      )}
    </>
  )
}

function EmpresasDelAdmin({ usuario }: { usuario: Usuario }) {
  const [consulta, reintentar] = useConsulta<ListaPaginada<Empresa>>('/api/empresas?tamano=100')
  if (consulta.estado === 'error') {
    return (
      <div className="mt-6">
        <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
      </div>
    )
  }
  const empresas = consulta.estado === 'lista' ? consulta.datos.elementos.filter((e) => e.activa) : null
  return <FormularioAlta usuario={usuario} empresas={empresas} />
}

interface PropsAlta {
  usuario: Usuario
  /** null mientras cargan (solo admin). */
  empresas: readonly Pick<Empresa, 'id' | 'nombre'>[] | null
}

function FormularioAlta({ usuario, empresas }: PropsAlta) {
  const navegar = useNavigate()
  const esAdmin = usuario.rol === 'admin'
  const pasos = usePasos(CAMPOS_POR_PASO)
  const unaSola = !esAdmin && empresas?.length === 1 ? empresas[0] : null

  const formulario = useFormulario({
    borrador: 'alta-de-equipo',
    inicial: { ...INICIAL, empresaId: unaSola?.id ?? '' },
    validar: (v) => validar(v, esAdmin),
    secciones: ['ficha'],
    alHallarErrores: pasos.alHallarErrores,
  })

  async function registrar() {
    let codigo = ''
    const listo = await formulario.enviar(async (v) => {
      codigo = (await registrarEquipo(cuerpo(v, esAdmin))).codigoQr
    })
    if (!listo) return
    const aviso = esAdmin
      ? formulario.valores.loQueBuscaCliente.trim()
        ? `Registraste el equipo ${codigo}. Su primer servicio quedó abierto en Ingreso.`
        : `Registraste el equipo ${codigo}. Ya está activo y su etiqueta está lista.`
      : `Registraste el equipo ${codigo}. Queda pendiente hasta que el técnico lo revise y lo confirme.`
    navegar(rutaFicha({ codigoQr: codigo }), { state: { aviso } })
  }

  const c = formulario.campo

  return (
    <FormularioPorPasos
      formulario={formulario}
      pasos={pasos}
      titulos={TITULOS}
      textoFinal="Registrar equipo"
      textoOcupado="Registrando…"
      cancelar="/equipos"
      alTerminar={registrar}
    >
      <PasoIdentificacion
        c={c}
        antes={
          unaSola ? (
            <p>
              <span className="font-semibold">Empresa:</span> {unaSola.nombre}
            </p>
          ) : (
            <Seleccion
              {...c('empresaId')}
              etiqueta="Empresa"
              vacia={empresas ? 'Elige la empresa' : 'Cargando empresas…'}
              disabled={!empresas}
              opciones={(empresas ?? []).map((e) => ({ valor: e.id, texto: e.nombre }))}
            />
          )
        }
      />
      <PasoFicha c={c} />
      <PasoMasDatos
        c={c}
        despues={
          esAdmin && (
            <AreaTexto
              {...c('loQueBuscaCliente')}
              etiqueta="Lo que busca el cliente"
              pista="Si recibes el equipo para un servicio, escríbelo y el servicio se abre en Ingreso."
              opcional
              maxLength={4000}
            />
          )
        }
      />
    </FormularioPorPasos>
  )
}
