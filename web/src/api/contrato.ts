// La app y la API hablan igual: cada respuesta de la API (contrato.gen.ts, que sale de su swagger.json) debe servir donde la
// app espera su tipo. Son solo tipos: si algo no coincide, falla npm run build y dice en qué campo.
import type { Respuestas } from './contrato.gen.ts'
import type {
  ArchivoDeEquipo,
  Autorizacion,
  CambioComponente,
  Coincidencia,
  ComponenteCambiado,
  Constancia,
  Correccion,
  CuentaCoincidente,
  DetalleProblema,
  Empresa,
  EmpresaDelUsuario,
  Equipo,
  EtapaServicio,
  EventoHistorial,
  Evidencia,
  FichaTecnica,
  Invitacion,
  InvitacionConsultada,
  ListaPaginada,
  ParteInterna,
  Privacidad,
  RespuestaTokens,
  ResultadoBusqueda,
  Servicio,
  SolicitudConConstancia,
  SolicitudDeBorrado,
  TrasladoReservado,
  UltimoServicio,
  Usuario,
  UsuarioAdministrado,
} from './tipos.ts'

/** Con qué tipo de la app se compara cada respuesta. Una respuesta nueva de la API obliga a agregarla aquí. */
interface TiposDeLaApp {
  ArchivoDeEquipoDto: ArchivoDeEquipo
  AutorizacionDto: Autorizacion
  CambioDto: CambioComponente
  CoincidenciaDto: Coincidencia
  ComponenteCambiadoDto: ComponenteCambiado
  ConstanciaDto: Constancia
  CorreccionDto: Correccion
  CuentaCoincidenteDto: CuentaCoincidente
  DatoPersonalCorregidoDto: Correccion['datosPersonales'][number]
  EmpresaDelUsuario: EmpresaDelUsuario
  EmpresaDto: Empresa
  EmpresaDtoListaPaginada: ListaPaginada<Empresa>
  EquipoDto: Equipo
  EquipoDtoListaPaginada: ListaPaginada<Equipo>
  EtapaDto: EtapaServicio
  EventoHistorialDto: EventoHistorial
  EventoHistorialDtoListaPaginada: ListaPaginada<EventoHistorial>
  EvidenciaDto: Evidencia
  FichaTecnicaDto: FichaTecnica
  InvitacionConsultada: InvitacionConsultada
  InvitacionDto: Invitacion
  ParteInternaDto: ParteInterna
  ParteInternaDtoListaPaginada: ListaPaginada<ParteInterna>
  PrivacidadDto: Privacidad
  ProblemDetails: DetalleProblema
  RespuestaMe: Usuario
  RespuestaTokens: RespuestaTokens
  ResultadoBusqueda: ResultadoBusqueda
  ServicioDto: Servicio
  SupresionDetalleDto: SolicitudConConstancia
  SupresionDto: SolicitudDeBorrado
  SupresionDtoListaPaginada: ListaPaginada<SolicitudDeBorrado>
  TrasladoDto: NonNullable<EventoHistorial['traslado']>
  TrasladoReservadoDto: TrasladoReservado
  UltimoServicioDto: UltimoServicio
  UsuarioDto: UsuarioAdministrado
  UsuarioDtoListaPaginada: ListaPaginada<UsuarioAdministrado>
  ValidationProblemDetails: DetalleProblema
}

type Cumple<Api extends App, App> = Api

export type ContratoComprobado = [
  // La API trae todo lo que la app espera, con el mismo tipo…
  Cumple<Respuestas, TiposDeLaApp>,
  // …y no responde nada que falte en la lista de arriba.
  Cumple<keyof Respuestas, keyof TiposDeLaApp>,
]
