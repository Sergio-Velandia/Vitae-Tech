// GENERADO por scripts/contrato-api.mjs desde el swagger.json de la API. No se edita a mano: npm run contrato.

export interface AceptarInvitacion {
  token?: string
  contrasena?: string
  versionAviso?: number | null
  acepto?: boolean
}

export interface ActualizarEmpresa {
  nombre?: string
  tipo?: TipoEmpresa | null
  contacto?: string
  activa?: boolean | null
  version?: number | null
}

export interface ActualizarUsuario {
  nombre?: string
  correo?: string
  activo?: boolean | null
  nuevaContrasena?: string | null
  version?: number | null
}

export interface ArchivoDeEquipoDto {
  id: string
  tipoContenido: string
  tamano: number
  creadoEn: string
  empresa: string
  numeroOrden: number | null
  descripcion: string | null
  esFotoActual: boolean
  borrado: boolean
}

export interface AutorizacionDto {
  versionAviso: number
  fecha: string
  medio: MedioAutorizacion
}

export interface AutorizarTratamiento {
  versionAviso?: number | null
  acepto?: boolean
}

export interface AvanceServicio {
  diagnostico?: DatosDiagnostico | null
  tratamiento?: DatosTratamiento | null
  entrega?: DatosEntrega | null
}

export interface BorrarCuenta {
  usuarioId?: string
  confirmo?: boolean
}

export interface BuscarDatos {
  fragmento?: string
}

export interface CambioDto {
  id: string
  equipoCodigo: string | null
  servicioId: string | null
  numeroOrden: number | null
  clase: ClaseCambio
  componente: string
  antes: string | null
  despues: string | null
  campoFicha: CampoFicha | null
  equipoOrigenId: string | null
  equipoOrigenCodigo: string | null
  equipoDestinoId: string | null
  equipoDestinoCodigo: string | null
  corregido: boolean
}

export type CampoFicha = 'procesador' | 'ram_gb' | 'almacenamiento_tipo' | 'almacenamiento_gb' | 'sistema_operativo' | 'version_so' | 'placa_base' | 'grafica' | 'fuente' | 'red' | 'perifericos' | 'software_principal' | 'antivirus'

export type ClaseCambio = 'hardware' | 'software'

export interface CoincidenciaDto {
  tabla: string
  registroId: string
  campo: string
  lugar: string
  antes: string
  despues: string
  equipoCodigo: string | null
  equipo: string | null
  tipoEvento: string | null
  fecha: string | null
  empresa: string | null
}

export interface ComponenteCambiadoDto {
  clase: ClaseCambio
  campoFicha: CampoFicha | null
  fecha: string
}

export interface ConfirmarBorrado {
  confirmo?: boolean
}

export interface ConfirmarEquipo {
  loQueBuscaCliente?: string
  identificacion?: DatosIdentificacion | null
  ficha?: DatosFicha | null
  versionEquipo?: number | null
}

export interface ConstanciaDto {
  fecha: string
  autorNombre: string
  lugar: string
  registroId: string
}

export interface ConsultarInvitacion {
  token?: string
}

export interface CorreccionCambio {
  cambioId?: string | null
  componente?: string
  antes?: string | null
  despues?: string | null
}

export interface CorreccionDto {
  objetivo: ObjetivoCorreccion
  eventoCorregidoId: string | null
  motivo: string
  versionAnterior: unknown
  versionNueva: unknown
  datosPersonales: DatoPersonalCorregidoDto[]
}

export interface CorreccionEquipo {
  identificacion?: DatosIdentificacion | null
  ficha?: DatosFicha | null
}

export interface CorreccionEtapa {
  servicioId?: string | null
  etapa?: Etapa | null
  loQueBuscaCliente?: string | null
  diagnostico?: string | null
  solucionPropuesta?: string | null
  loQueSeHizo?: string | null
  motivo?: string | null
  observacion?: string | null
  fecha?: string | null
}

export interface CrearEmpresa {
  nombre?: string
  tipo?: TipoEmpresa | null
  contacto?: string
}

export interface CrearEquipo {
  empresaId?: string | null
  codigoQr?: string | null
  tipo?: TipoEquipo | null
  marca?: string
  modelo?: string
  serial?: string | null
  codigoInterno?: string | null
  ficha?: DatosFicha | null
  loQueBuscaCliente?: string | null
  queLePasa?: string | null
}

export interface CrearUsuario {
  nombre?: string
  correo?: string
  contrasena?: string | null
  rol?: Rol
  personaAutorizo?: boolean
}

export interface CuentaCoincidenteDto {
  id: string
  nombre: string
  correo: string
}

export interface DatoPersonalCorregidoDto {
  campo: string
  valorAnterior: string | null
  valorNuevo: string | null
}

export interface DatosCambio {
  clase?: ClaseCambio | null
  componente?: string
  antes?: string | null
  despues?: string | null
  campoFicha?: CampoFicha | null
  valorFicha?: string | null
  equipoOrigenId?: string | null
  equipoDestinoId?: string | null
}

export interface DatosDiagnostico {
  fecha?: string | null
  diagnostico?: string
  solucionPropuesta?: string
  observacion?: string | null
}

export interface DatosEntrega {
  fecha?: string | null
  observacion?: string | null
}

export interface DatosFicha {
  procesador?: string
  ramGb?: number
  almacenamientoTipo?: TipoAlmacenamiento | null
  almacenamientoGb?: number
  sistemaOperativo?: string
  versionSo?: string
  usoPrincipal?: string
  asignadoA?: string
  fechaCompra?: string | null
  garantiaHasta?: string | null
  placaBase?: string | null
  grafica?: string | null
  fuente?: string | null
  red?: string | null
  perifericos?: string | null
  estadoFisico?: EstadoFisico | null
  softwarePrincipal?: string | null
  antivirus?: string | null
  licenciasAlDia?: boolean | null
  ubicacion?: string | null
  horarioUso?: string | null
}

export interface DatosIdentificacion {
  tipo?: TipoEquipo | null
  marca?: string
  modelo?: string
  serial?: string | null
  codigoInterno?: string | null
}

export interface DatosMotivo {
  motivo?: string
  versionEquipo?: number | null
}

export interface DatosTratamiento {
  fecha?: string | null
  loQueSeHizo?: string
  motivo?: string
  observacion?: string | null
  cambios?: DatosCambio[] | null
  versionEquipo?: number | null
}

export interface EmpresaDelUsuario {
  id: string
  nombre: string
  tipo: TipoEmpresa
}

export interface EmpresaDto {
  id: string
  nombre: string
  tipo: TipoEmpresa
  contacto: string
  activa: boolean
  version: number
}

export interface EmpresaDtoListaPaginada {
  elementos: EmpresaDto[]
  pagina: number
  tamano: number
  total: number
}

export interface EquipoDto {
  id: string
  empresaId: string
  empresaNombre: string
  codigoQr: string
  tipo: TipoEquipo
  marca: string
  modelo: string
  serial: string | null
  codigoInterno: string | null
  estado: EstadoEquipo
  registradoEn: string | null
  enLaEmpresaDesde: string
  ficha: FichaTecnicaDto | null
  tieneFoto: boolean
  version: number
  ultimoServicio: UltimoServicioDto | null
  queLePasa: string | null
  motivoRechazo: string | null
  fotoBorrada: boolean
}

export interface EquipoDtoListaPaginada {
  elementos: EquipoDto[]
  pagina: number
  tamano: number
  total: number
}

export type EstadoEquipo = 'pendiente' | 'activo' | 'de_baja' | 'rechazado'

export type EstadoFisico = 'bueno' | 'regular' | 'malo'

export type Etapa = 'ingreso' | 'diagnostico' | 'tratamiento' | 'entrega'

export interface EtapaDto {
  etapa: Etapa
  fecha: string
  autorId: string
  autorNombre: string
  diagnostico: string | null
  solucionPropuesta: string | null
  loQueSeHizo: string | null
  motivo: string | null
  observacion: string | null
  corregida: boolean
}

export interface EventoHistorialDto {
  id: string
  tipo: TipoEvento
  fecha: string
  autorId: string
  autorNombre: string
  rolAutor: Rol
  motivo: string | null
  versionAnterior: unknown
  servicio: ServicioDto | null
  cambio: CambioDto | null
  correccion: CorreccionDto | null
  queLePasa: string | null
  traslado: TrasladoDto | null
}

export interface EventoHistorialDtoListaPaginada {
  elementos: EventoHistorialDto[]
  pagina: number
  tamano: number
  total: number
}

export interface EvidenciaDto {
  id: string
  tipo: TipoEvidencia
  descripcion: string | null
  tipoContenido: string
  tamano: number
  fecha: string
  autorId: string
  autorNombre: string
  borrada: boolean
}

export interface FichaTecnicaDto {
  procesador: string
  ramGb: number
  almacenamientoTipo: TipoAlmacenamiento
  almacenamientoGb: number
  sistemaOperativo: string
  versionSo: string
  usoPrincipal: string
  asignadoA: string
  fechaCompra: string | null
  garantiaHasta: string | null
  placaBase: string | null
  grafica: string | null
  fuente: string | null
  red: string | null
  perifericos: string | null
  estadoFisico: EstadoFisico | null
  softwarePrincipal: string | null
  antivirus: string | null
  licenciasAlDia: boolean | null
  ubicacion: string | null
  horarioUso: string | null
}

export interface InvitacionConsultada {
  pideAutorizacion: boolean
}

export interface InvitacionDto {
  enlace: string
  expiraEn: string
}

export type MedioAutorizacion = 'invitacion' | 'al_entrar' | 'declarada_por_tecnico'

export type MedioSolicitud = 'correo' | 'telefono' | 'en_persona' | 'otro_medio'

export interface NuevaCorreccion {
  motivo?: string
  etapa?: CorreccionEtapa | null
  cambio?: CorreccionCambio | null
  equipo?: CorreccionEquipo | null
  versionEquipo?: number | null
}

export interface NuevaSupresion {
  solicitadaEn?: string | null
  medio?: MedioSolicitud | null
  usuarioId?: string | null
}

export interface NuevaVersionInterna {
  versionActual?: number | null
  notas?: string | null
  precio?: number | null
  minutosInvertidos?: number | null
  motivoCambio?: string | null
}

export interface NuevoServicio {
  loQueBuscaCliente?: string
  fecha?: string | null
  diagnostico?: DatosDiagnostico | null
  tratamiento?: DatosTratamiento | null
  entrega?: DatosEntrega | null
}

export interface NuevoTraslado {
  empresaId?: string | null
  motivo?: string
  diagnostico?: string
  ficha?: DatosFicha | null
  codigoInterno?: string | null
  versionEquipo?: number | null
}

export type ObjetivoCorreccion = 'evento' | 'equipo'

export interface ParteInternaDto {
  id: string
  eventoId: string
  tipoEvento: TipoEvento
  fechaEvento: string
  numeroOrden: number | null
  version: number
  notas: string | null
  precio: number | null
  minutosInvertidos: number | null
  motivoCambio: string | null
  fecha: string
  autorId: string
  autorNombre: string
}

export interface ParteInternaDtoListaPaginada {
  elementos: ParteInternaDto[]
  pagina: number
  tamano: number
  total: number
}

export interface PrivacidadDto {
  version: number
  publicadoEn: string
  aviso: string
  politica: string
  responsable: string
  correo: string
  telefono: string | null
}

export interface ProblemDetails {
  type: string | null
  title: string | null
  status: number | null
  detail: string | null
  instance: string | null
}

export interface RegistroElegido {
  tabla?: string
  registroId?: string
  campo?: string
}

export interface RespuestaMe {
  id: string
  nombre: string
  correo: string
  rol: Rol
  empresas: EmpresaDelUsuario[]
  autorizacionPendiente: boolean
}

export interface RespuestaTokens {
  tokenAcceso: string
  expiraEn: string
  refreshExpiraEn: string
  tipoToken: string
}

export interface ResultadoBusqueda {
  coincidencias: CoincidenciaDto[]
  hayMas: boolean
  cuentas: CuentaCoincidenteDto[]
}

export type Rol = 'admin' | 'cliente'

export interface ServicioDto {
  id: string
  equipoId: string
  numeroOrden: number
  fecha: string
  autorId: string
  autorNombre: string
  loQueBuscaCliente: string
  etapaActual: Etapa
  entregado: boolean
  etapas: EtapaDto[]
  cambios: CambioDto[]
  evidencias: EvidenciaDto[]
}

export interface SolicitudLogin {
  correo?: string
  contrasena?: string
}

export interface SupresionDetalleDto {
  solicitud: SupresionDto
  constancia: ConstanciaDto[]
}

export interface SupresionDto {
  id: string
  usuarioId: string | null
  usuarioNombre: string | null
  cuentaBorrada: boolean
  solicitadaEn: string
  limite: string
  medio: MedioSolicitud
  registradaEn: string
  atendidaEn: string | null
  borrados: number
}

export interface SupresionDtoListaPaginada {
  elementos: SupresionDto[]
  pagina: number
  tamano: number
  total: number
}

export interface TacharDatos {
  fragmento?: string
  registros?: RegistroElegido[]
  confirmo?: boolean
}

export type TipoAlmacenamiento = 'hdd' | 'ssd' | 'nvme' | 'emmc' | 'otro'

export type TipoEmpresa = 'empresa' | 'persona_natural'

export type TipoEquipo = 'escritorio' | 'portatil' | 'todo_en_uno' | 'servidor'

export type TipoEvento = 'alta' | 'confirmacion' | 'rechazo' | 'baja' | 'servicio' | 'cambio_componente' | 'correccion' | 'traslado'

export type TipoEvidencia = 'resultado_herramienta' | 'foto' | 'captura'

export interface TrasladoDto {
  diagnostico: string
}

export interface TrasladoReservadoDto {
  id: string
  fecha: string
  empresaOrigenId: string
  empresaOrigenNombre: string
  empresaDestinoId: string
  empresaDestinoNombre: string
  motivo: string
}

export interface UltimoServicioDto {
  id: string
  numeroOrden: number
  etapa: Etapa
  fecha: string
}

export interface UsuarioDto {
  id: string
  nombre: string
  correo: string
  rol: Rol
  activo: boolean
  datosBorradosEn: string | null
  empresaIds: string[]
  tieneContrasena: boolean
  autorizaciones: AutorizacionDto[]
  version: number
}

export interface UsuarioDtoListaPaginada {
  elementos: UsuarioDto[]
  pagina: number
  tamano: number
  total: number
}

export interface ValidationProblemDetails {
  type: string | null
  title: string | null
  status: number | null
  detail: string | null
  instance: string | null
  errors: Record<string, string[]>
}

/** Todo lo que responde la API. contrato.ts debe decir con qué tipo de la app se compara cada uno. */
export interface Respuestas {
  ArchivoDeEquipoDto: ArchivoDeEquipoDto
  AutorizacionDto: AutorizacionDto
  CambioDto: CambioDto
  CoincidenciaDto: CoincidenciaDto
  ComponenteCambiadoDto: ComponenteCambiadoDto
  ConstanciaDto: ConstanciaDto
  CorreccionDto: CorreccionDto
  CuentaCoincidenteDto: CuentaCoincidenteDto
  DatoPersonalCorregidoDto: DatoPersonalCorregidoDto
  EmpresaDelUsuario: EmpresaDelUsuario
  EmpresaDto: EmpresaDto
  EmpresaDtoListaPaginada: EmpresaDtoListaPaginada
  EquipoDto: EquipoDto
  EquipoDtoListaPaginada: EquipoDtoListaPaginada
  EtapaDto: EtapaDto
  EventoHistorialDto: EventoHistorialDto
  EventoHistorialDtoListaPaginada: EventoHistorialDtoListaPaginada
  EvidenciaDto: EvidenciaDto
  FichaTecnicaDto: FichaTecnicaDto
  InvitacionConsultada: InvitacionConsultada
  InvitacionDto: InvitacionDto
  ParteInternaDto: ParteInternaDto
  ParteInternaDtoListaPaginada: ParteInternaDtoListaPaginada
  PrivacidadDto: PrivacidadDto
  ProblemDetails: ProblemDetails
  RespuestaMe: RespuestaMe
  RespuestaTokens: RespuestaTokens
  ResultadoBusqueda: ResultadoBusqueda
  ServicioDto: ServicioDto
  SupresionDetalleDto: SupresionDetalleDto
  SupresionDto: SupresionDto
  SupresionDtoListaPaginada: SupresionDtoListaPaginada
  TrasladoDto: TrasladoDto
  TrasladoReservadoDto: TrasladoReservadoDto
  UltimoServicioDto: UltimoServicioDto
  UsuarioDto: UsuarioDto
  UsuarioDtoListaPaginada: UsuarioDtoListaPaginada
  ValidationProblemDetails: ValidationProblemDetails
}
