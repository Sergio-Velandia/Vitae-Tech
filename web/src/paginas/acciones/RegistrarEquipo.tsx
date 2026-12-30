// Alta de un equipo. El técnico lo registra activo, con su ficha técnica, en tres pasos (y puede abrir su primer
// servicio). El cliente llena una sola página con lo que sabe: qué equipo es y qué le pasa (RF-07). Queda pendiente
// hasta que el técnico complete los datos y lo confirme.
import { useLocation, useNavigate } from 'react-router'
import { registrarEquipo, rutaFicha } from '../../api/equipos.ts'
import type { Empresa, EmpresaDelUsuario, ListaPaginada, TipoEquipo } from '../../api/tipos.ts'
import { ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { Aviso } from '../../componentes/Aviso.tsx'
import { AreaTexto, Seleccion } from '../../componentes/Controles.tsx'
import { Formulario } from '../../componentes/Formulario.tsx'
import { FormularioPorPasos } from '../../componentes/FormularioPorPasos.tsx'
import { TituloPagina } from '../../componentes/Marcos.tsx'
import { useUsuario } from '../../sesion/contexto.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { useFormulario, type Errores, type PropsDeCampo } from '../../utilidades/useFormulario.ts'
import { usePasos } from '../../utilidades/usePasos.ts'
import { useTitulo } from '../../utilidades/useTitulo.ts'
import { IdentificacionDelCliente, PasoFicha, PasoIdentificacion, PasoMasDatos } from './CamposDelEquipo.tsx'
import { ALTA_DEL_CLIENTE,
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

const SIN_EMPRESA = 'Elige la empresa dueña del equipo.'

function validar(v: Valores): Errores {
  return {
    empresaId: v.empresaId ? undefined : SIN_EMPRESA,
    ...validarDatos(v),
    loQueBuscaCliente:
      v.loQueBuscaCliente.trim() && (v.loQueBuscaCliente.trim().length < 5 || v.loQueBuscaCliente.trim().length > 4000)
        ? 'Debe tener entre 5 y 4000 caracteres.'
        : undefined,
  }
}

function cuerpo(v: Valores) {
  return {
    empresaId: v.empresaId,
    ...identificacionDe(v),
    ficha: fichaDe(v),
    ...(v.loQueBuscaCliente.trim() ? { loQueBuscaCliente: v.loQueBuscaCliente.trim() } : {}),
  }
}

export function PaginaRegistrarEquipo() {
  useTitulo('Registrar equipo')
  const usuario = useUsuario()
  return (
    <>
      <TituloPagina>Registrar equipo</TituloPagina>
      {usuario.rol === 'admin' ? (
        <EmpresasDelAdmin />
      ) : usuario.empresas.length === 0 ? (
        <div className="mt-6">
          <Aviso tipo="informacion">Tu cuenta todavía no tiene empresas. Pídele al técnico que te asigne la tuya.</Aviso>
        </div>
      ) : (
        <FormularioDelCliente empresas={usuario.empresas} />
      )}
    </>
  )
}

function validarDelCliente(v: typeof ALTA_DEL_CLIENTE): Errores {
  const { tipo, marca, modelo } = validarDatos({ ...DATOS_VACIOS, ...v }, false)
  const problema = v.queLePasa.trim()
  return {
    empresaId: v.empresaId ? undefined : SIN_EMPRESA,
    tipo,
    marca,
    modelo,
    queLePasa: !problema
      ? 'Cuenta qué le pasa al equipo.'
      : problema.length < 5 || problema.length > 4000
        ? 'Debe tener entre 5 y 4000 caracteres.'
        : undefined,
  }
}

function FormularioDelCliente({ empresas }: { empresas: readonly EmpresaDelUsuario[] }) {
  const navegar = useNavigate()
  // Viene de "Registrarlo de nuevo" en un registro rechazado.
  const copia = (useLocation().state as { copia?: typeof ALTA_DEL_CLIENTE } | null)?.copia
  const formulario = useFormulario({
    // Con su propio borrador: la copia no se mezcla con un alta a medio escribir.
    borrador: copia ? 'alta-de-equipo:copia' : 'alta-de-equipo',
    inicial: { ...ALTA_DEL_CLIENTE, empresaId: empresas.length === 1 ? empresas[0]!.id : '', ...copia },
    validar: validarDelCliente,
  })
  const c = formulario.campo

  async function registrar() {
    let codigo = ''
    const listo = await formulario.enviar(async (v) => {
      const equipo = await registrarEquipo({
        empresaId: v.empresaId,
        tipo: v.tipo as TipoEquipo,
        marca: v.marca.trim(),
        modelo: v.modelo.trim(),
        serial: v.serial.trim() || null,
        queLePasa: v.queLePasa.trim(),
      })
      codigo = equipo.codigoQr
    })
    if (!listo) return
    const aviso = `Registraste el equipo ${codigo}. Queda pendiente hasta que el técnico complete sus datos y lo confirme.`
    navegar(rutaFicha({ codigoQr: codigo }), { state: { aviso } })
  }

  return (
    <>
      <p className="mt-2 max-w-prose text-secundario">Cuéntanos qué equipo es y qué le pasa. Los datos técnicos los completa el técnico.</p>
      <Formulario formulario={formulario} alEnviar={registrar} textoEnviar="Registrar equipo" textoOcupado="Registrando…" cancelar="/equipos">
        <IdentificacionDelCliente
          c={c}
          antes={
            empresas.length === 1 ? (
              <p>
                <span className="font-semibold">Empresa:</span> {empresas[0]!.nombre}
              </p>
            ) : (
              <EmpresaDelEquipo {...c('empresaId')} empresas={empresas} />
            )
          }
        />
        <AreaTexto
          {...c('queLePasa')}
          etiqueta="Qué le pasa al equipo"
          pista="Con tus palabras: qué falla o qué necesitas."
          maxLength={4000}
          rows={5}
        />
      </Formulario>
    </>
  )
}

/** `empresas` es null mientras cargan (solo admin). */
function EmpresaDelEquipo({ empresas, ...campo }: PropsDeCampo & { empresas: readonly Pick<Empresa, 'id' | 'nombre'>[] | null }) {
  return (
    <Seleccion
      {...campo}
      etiqueta="Empresa"
      vacia={empresas ? 'Elige la empresa' : 'Cargando empresas…'}
      disabled={!empresas}
      opciones={(empresas ?? []).map((e) => ({ valor: e.id, texto: e.nombre }))}
    />
  )
}

function EmpresasDelAdmin() {
  const [consulta, reintentar] = useConsulta<ListaPaginada<Empresa>>('/api/empresas?tamano=100')
  if (consulta.estado === 'error') {
    return (
      <div className="mt-6">
        <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
      </div>
    )
  }
  const empresas = consulta.estado === 'lista' ? consulta.datos.elementos.filter((e) => e.activa) : null
  return <FormularioDelTecnico empresas={empresas} />
}

function FormularioDelTecnico({ empresas }: { empresas: readonly Empresa[] | null }) {
  const navegar = useNavigate()
  const pasos = usePasos(CAMPOS_POR_PASO)

  const formulario = useFormulario({
    borrador: 'alta-de-equipo',
    inicial: INICIAL,
    validar,
    secciones: ['ficha'],
    alHallarErrores: pasos.alHallarErrores,
  })

  async function registrar() {
    let codigo = ''
    const listo = await formulario.enviar(async (v) => {
      codigo = (await registrarEquipo(cuerpo(v))).codigoQr
    })
    if (!listo) return
    const aviso = formulario.valores.loQueBuscaCliente.trim()
      ? `Registraste el equipo ${codigo}. Su primer servicio quedó abierto en Ingreso.`
      : `Registraste el equipo ${codigo}. Ya está activo y su etiqueta está lista.`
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
      terminaEnRepaso={false}
      alTerminar={registrar}
    >
      <PasoIdentificacion c={c} antes={<EmpresaDelEquipo {...c('empresaId')} empresas={empresas} />} />
      <PasoFicha c={c} />
      <PasoMasDatos
        c={c}
        despues={
          <AreaTexto
            {...c('loQueBuscaCliente')}
            etiqueta="Lo que busca el cliente"
            pista="Si recibes el equipo para un servicio, escríbelo y el servicio se abre en Ingreso."
            opcional
            maxLength={4000}
          />
        }
      />
    </FormularioPorPasos>
  )
}
