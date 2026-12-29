// Cómo se escriben los datos en pantalla: igual que en los PDF de la API (TextosPdf), para que la ficha y el
// documento impreso digan lo mismo. Fechas en hora de Colombia, sin depender de la zona horaria del celular.
import type {
  Equipo,
  EstadoEquipo,
  EstadoFisico,
  Etapa,
  Rol,
  TipoAlmacenamiento,
  TipoEmpresa,
  TipoEquipo,
  TipoEvidencia,
} from '../api/tipos.ts'

/** Colombia está en UTC−5 todo el año, sin horario de verano. */
const DESFASE_COLOMBIA_MS = -5 * 3_600_000

const MESES = [
  'enero', 'febrero', 'marzo', 'abril', 'mayo', 'junio', 'julio', 'agosto', 'septiembre', 'octubre', 'noviembre',
  'diciembre',
]

const enColombia = (iso: string) => new Date(Date.parse(iso) + DESFASE_COLOMBIA_MS)
const dosCifras = (n: number) => String(n).padStart(2, '0')

/** "20 de noviembre de 2026" */
export function fecha(iso: string): string {
  const local = enColombia(iso)
  return `${local.getUTCDate()} de ${MESES[local.getUTCMonth()]} de ${local.getUTCFullYear()}`
}

/** "20 de noviembre" */
export const diaYMes = (iso: string) => fecha(iso).replace(/ de \d+$/, '')

/** "13:38" */
export function horaColombia(iso: string): string {
  const local = enColombia(iso)
  return `${dosCifras(local.getUTCHours())}:${dosCifras(local.getUTCMinutes())}`
}

/** "20 de noviembre de 2026, 13:38" */
export const fechaHora = (iso: string) => `${fecha(iso)}, ${horaColombia(iso)}`

/** El día con dos cifras, el mes (de 0 a 11) y el año, en Colombia. */
export function partesDeFecha(iso: string) {
  const local = enColombia(iso)
  return { dia: dosCifras(local.getUTCDate()), mes: local.getUTCMonth(), anio: local.getUTCFullYear() }
}

/** "dic 2026" */
export function mesCorto(iso: string): string {
  const { mes, anio } = partesDeFecha(iso)
  return `${MESES[mes]!.slice(0, 3)} ${anio}`
}

/** Cuánto lleva abierto un servicio, en días del calendario de Colombia: "Lleva 2 días". */
export function cuantoLleva(desde: string, ahora = Date.now()): string {
  const DIA_MS = 24 * 3_600_000
  const numeroDeDia = (ms: number) => Math.floor((ms + DESFASE_COLOMBIA_MS) / DIA_MS)
  const dias = Math.max(0, numeroDeDia(ahora) - numeroDeDia(Date.parse(desde)))
  if (dias === 0) return 'Ingresó hoy'
  return dias === 1 ? 'Lleva 1 día' : `Lleva ${dias} días`
}

/** "1 segundo", "37 segundos" */
export const enSegundos = (segundos: number) => (segundos === 1 ? '1 segundo' : `${segundos} segundos`)

/** Un día sin hora ("2026-03-15"), como la fecha de compra. */
export function dia(texto: string): string {
  const [anio, mes, diaDelMes] = texto.split('-').map(Number)
  if (!anio || !mes || !diaDelMes) return texto
  return `${diaDelMes} de ${MESES[mes - 1]} de ${anio}`
}

/** El número de la orden con seis cifras, como en un talonario: 000128. */
export const numeroOrden = (numero: number) => String(numero).padStart(6, '0')

/** El id de un servicio en la línea de vida, para llegar a él con un enlace. */
export const anclaDeServicio = (numero: number) => `servicio-${numeroOrden(numero)}`

export function tamanoArchivo(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`
  return `${(bytes / (1024 * 1024)).toFixed(1).replace('.', ',')} MB`
}

export const NOMBRE_TIPO_EQUIPO: Record<TipoEquipo, string> = {
  escritorio: 'Escritorio',
  portatil: 'Portátil',
  todo_en_uno: 'Todo en uno',
  servidor: 'Servidor',
}

export const NOMBRE_ESTADO: Record<EstadoEquipo, string> = {
  pendiente: 'Pendiente de revisión',
  activo: 'Activo',
  de_baja: 'De baja',
  rechazado: 'Rechazado',
}

export const NOMBRE_ALMACENAMIENTO: Record<TipoAlmacenamiento, string> = {
  hdd: 'HDD',
  ssd: 'SSD',
  nvme: 'NVMe',
  emmc: 'eMMC',
  otro: 'Otro',
}

export const NOMBRE_ESTADO_FISICO: Record<EstadoFisico, string> = { bueno: 'Bueno', regular: 'Regular', malo: 'Malo' }

/** El vocabulario de la historia clínica (capa A): las etapas de un servicio. */
export const ETAPAS: readonly Etapa[] = ['ingreso', 'diagnostico', 'tratamiento', 'entrega']
export const NOMBRE_ETAPA: Record<Etapa, string> = {
  ingreso: 'Ingreso',
  diagnostico: 'Diagnóstico',
  tratamiento: 'Tratamiento',
  entrega: 'Entrega',
}

/** Lo que significa cada etapa para quien no es del oficio: qué ya pasó y qué falta. */
export const ETAPA_PARA_EL_CLIENTE: Record<Etapa, string> = {
  ingreso: 'El técnico ya recibió el equipo. Falta encontrar la falla.',
  diagnostico: 'El técnico ya encontró la falla. Falta repararla.',
  tratamiento: 'El técnico ya hizo el trabajo. Falta entregarte el equipo.',
  entrega: 'El técnico ya entregó el equipo.',
}

/** La etapa que sigue y el texto del botón que la registra. La última se llama Entrega, nunca "alta". */
export const SIGUIENTE_ETAPA: Record<Etapa, { etapa: Exclude<Etapa, 'ingreso'>; boton: string } | null> = {
  ingreso: { etapa: 'diagnostico', boton: 'Registrar diagnóstico' },
  diagnostico: { etapa: 'tratamiento', boton: 'Registrar tratamiento' },
  tratamiento: { etapa: 'entrega', boton: 'Registrar entrega' },
  entrega: null,
}

/** Si el equipo tiene un servicio sin entregar. Puede estar de baja: el técnico lo termina igual. */
export const conServicioAbierto = ({ ultimoServicio }: Pick<Equipo, 'ultimoServicio'>) =>
  ultimoServicio !== null && ultimoServicio.etapa !== 'entrega'

/** El último servicio de un equipo, en una frase. */
export function textoUltimoServicio({ ultimoServicio, registradoEn, enLaEmpresaDesde }: Pick<Equipo, 'ultimoServicio' | 'registradoEn' | 'enLaEmpresaDesde'>): string {
  if (!ultimoServicio) return `Sin servicios todavía. ${registradoEn === enLaEmpresaDesde ? 'Registrado' : 'En esta empresa desde'} el ${fecha(enLaEmpresaDesde)}.`
  if (ultimoServicio.etapa === 'entrega') return `Último servicio: entregado el ${fecha(ultimoServicio.fecha)}.`
  return `Servicio en curso desde el ${fecha(ultimoServicio.fecha)}, en ${NOMBRE_ETAPA[ultimoServicio.etapa]}.`
}

export const NOMBRE_EVIDENCIA: Record<TipoEvidencia, string> = {
  resultado_herramienta: 'Resultado de herramienta',
  foto: 'Foto',
  captura: 'Captura',
}

/** Quién registró un evento: el rol, como en el PDF. */
export const quien = (rol: Rol) => (rol === 'admin' ? 'el técnico' : 'el cliente')

export const siNo = (valor: boolean) => (valor ? 'Sí' : 'No')

export const NOMBRE_CAMPO: Record<string, string> = {
  tipo: 'Tipo',
  marca: 'Marca',
  modelo: 'Modelo',
  serial: 'Serial',
  codigoInterno: 'Código interno',
  procesador: 'Procesador',
  ramGb: 'RAM',
  almacenamientoTipo: 'Tipo de almacenamiento',
  almacenamientoGb: 'Almacenamiento',
  sistemaOperativo: 'Sistema operativo',
  versionSo: 'Versión del sistema',
  usoPrincipal: 'Uso principal',
  asignadoA: 'Asignado a',
  fechaCompra: 'Fecha de compra',
  garantiaHasta: 'Garantía hasta',
  placaBase: 'Placa base',
  grafica: 'Gráfica',
  fuente: 'Fuente de poder',
  red: 'Red',
  perifericos: 'Periféricos',
  estadoFisico: 'Estado físico',
  softwarePrincipal: 'Software principal',
  antivirus: 'Antivirus',
  licenciasAlDia: 'Licencias al día',
  ubicacion: 'Ubicación',
  horarioUso: 'Horario de uso',
  fotoAdjuntoId: 'Foto del equipo',
  loQueBuscaCliente: 'Lo que busca el cliente',
  diagnostico: 'Diagnóstico',
  solucionPropuesta: 'Solución propuesta',
  loQueSeHizo: 'Lo que se hizo',
  motivo: 'Por qué se hizo',
  observacion: 'Observación',
  fecha: 'Fecha',
  componente: 'Componente',
  antes: 'Antes',
  despues: 'Después',
}

/** Nombre de un campo en camelCase ("ramGb") o snake_case ("ram_gb"). */
export function nombreCampo(clave: string): string {
  const camel = clave.replace(/_([a-z])/g, (_, letra: string) => letra.toUpperCase())
  return NOMBRE_CAMPO[camel] ?? clave
}

/** Un valor de las versiones de una corrección, escrito para quien lee. */
export function valorCampo(clave: string, valor: unknown): string {
  if (clave === 'fotoAdjuntoId') return valor == null ? 'sin foto' : 'con foto'
  if (valor == null || valor === '') return '(vacío)'
  if (typeof valor === 'boolean') return siNo(valor)
  if (typeof valor === 'number') return clave === 'ramGb' || clave === 'almacenamientoGb' ? `${valor} GB` : String(valor)
  if (typeof valor !== 'string') return JSON.stringify(valor)
  if (clave === 'fecha' && !Number.isNaN(Date.parse(valor))) return fechaHora(valor)
  if ((clave === 'fechaCompra' || clave === 'garantiaHasta') && /^\d{4}-\d{2}-\d{2}$/.test(valor)) return dia(valor)
  if (clave === 'tipo' && valor in NOMBRE_TIPO_EQUIPO) return NOMBRE_TIPO_EQUIPO[valor as TipoEquipo]
  if (clave === 'almacenamientoTipo' && valor in NOMBRE_ALMACENAMIENTO) {
    return NOMBRE_ALMACENAMIENTO[valor as TipoAlmacenamiento]
  }
  if (clave === 'estadoFisico' && valor in NOMBRE_ESTADO_FISICO) return NOMBRE_ESTADO_FISICO[valor as EstadoFisico]
  return valor
}

/** Una fecha de la API como valor de un campo datetime-local, en hora de Colombia: "2026-12-18T13:38". */
export const aHoraColombia = (iso: string) => new Date(Date.parse(iso) - 5 * 3_600_000).toISOString().slice(0, 16)

/** Un valor de datetime-local escrito en hora de Colombia, como fecha para la API. */
export const desdeHoraColombia = (local: string) => new Date(`${local}:00-05:00`).toISOString()

/** "$ 180.000": pesos colombianos sin decimales. */
export const pesos = (valor: number) => `$ ${valor.toLocaleString('es-CO', { maximumFractionDigits: 0 })}`

/** "90 minutos (1 h 30 min)". */
export function duracion(minutos: number): string {
  const texto = minutos === 1 ? '1 minuto' : `${minutos.toLocaleString('es-CO')} minutos`
  if (minutos < 60) return texto
  const horas = Math.floor(minutos / 60)
  const resto = minutos % 60
  return `${texto} (${horas} h${resto ? ` ${resto} min` : ''})`
}

/** Un precio escrito por una persona ("180.000", "$ 180 000") como número; null si no es un entero. */
export function leerPesos(texto: string): number | null {
  const limpio = texto.replace(/[$\s.]/g, '')
  return /^\d+$/.test(limpio) ? Number(limpio) : null
}

export const NOMBRE_TIPO_EMPRESA: Record<TipoEmpresa, string> = { empresa: 'Empresa', persona_natural: 'Persona natural' }
