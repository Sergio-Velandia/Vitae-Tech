import { useNavigate, useSearchParams } from 'react-router'
import { rutaUsuarios } from '../../../api/administracion.ts'
import { registrarSolicitud } from '../../../api/supresiones.ts'
import type { MedioSolicitud } from '../../../api/contrato.gen.ts'
import type { ListaPaginada, SolicitudConConstancia, UsuarioAdministrado } from '../../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../../arranque/EnPagina.tsx'
import { CampoFecha } from '../../../componentes/CampoFecha.tsx'
import { Columnas } from '../../../componentes/Columnas.tsx'
import { Seleccion } from '../../../componentes/Controles.tsx'
import { Formulario } from '../../../componentes/Formulario.tsx'
import { useConsulta } from '../../../utilidades/useConsulta.ts'
import { errorDeFecha, hoyEnColombia } from '../../../utilidades/fechas.ts'
import { useFormulario } from '../../../utilidades/useFormulario.ts'
import { EncabezadoDetalle } from '../comun.tsx'
import { LISTA, MEDIO, rutaDe } from './comun.ts'

export function PaginaNuevoBorrado() {
  const [consulta, reintentar] = useConsulta<ListaPaginada<UsuarioAdministrado>>(rutaUsuarios())
  return (
    <>
      <EncabezadoDetalle volver={LISTA} textoVolver="Borrado de datos" titulo="Registrar solicitud de borrado">
        Todavía no se borra nada: después buscas los datos y confirmas cada borrado.
      </EncabezadoDetalle>
      {consulta.estado === 'cargando' && (
        <div className="mt-6">
          <CargaEnPagina texto="Cargando cuentas" />
        </div>
      )}
      {consulta.estado === 'error' && (
        <div className="mt-6">
          <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
        </div>
      )}
      {consulta.estado === 'lista' && (
        <FormularioSolicitud cuentas={consulta.datos.elementos.filter((u) => u.rol === 'cliente' && !u.datosBorradosEn)} />
      )}
    </>
  )
}

const validar = (v: { solicitadaEn: string; medio: string; usuarioId: string }) => ({
  solicitadaEn: !v.solicitadaEn
    ? 'Escribe qué día llegó la solicitud.'
    : (errorDeFecha(v.solicitadaEn) ?? (v.solicitadaEn > hoyEnColombia() ? 'Ese día todavía no llega.' : undefined)),
  medio: v.medio ? undefined : 'Elige cómo llegó la solicitud.',
})

function FormularioSolicitud({ cuentas }: { cuentas: UsuarioAdministrado[] }) {
  const navegar = useNavigate()
  const elegida = useSearchParams()[0].get('cuenta')
  // Sin borrador: diría de quién es la solicitud, y quedaría guardado en la pestaña.
  const formulario = useFormulario({
    borrador: null,
    inicial: { solicitadaEn: hoyEnColombia(), medio: '', usuarioId: cuentas.some((c) => c.id === elegida) ? elegida! : '' },
    validar,
  })

  async function enviar() {
    let creada: SolicitudConConstancia | null = null
    const listo = await formulario.enviar(async (v) => {
      creada = await registrarSolicitud({ solicitadaEn: v.solicitadaEn, medio: v.medio as MedioSolicitud, usuarioId: v.usuarioId || null })
    })
    if (listo && creada) navegar(rutaDe((creada as SolicitudConConstancia).solicitud), { state: { aviso: 'Registraste la solicitud. Ahora busca los datos.' } })
  }

  return (
    <Formulario formulario={formulario} alEnviar={enviar} textoEnviar="Registrar solicitud" textoOcupado="Registrando…" cancelar={LISTA}>
      <Columnas>
        <CampoFecha
          {...formulario.campo('solicitadaEn')}
          etiqueta="Día en que llegó"
          pista="Desde el día siguiente cuentan los 15 días hábiles."
          max={hoyEnColombia()}
        />
        <Seleccion
          {...formulario.campo('medio')}
          etiqueta="Cómo llegó"
          vacia="Elige una opción"
          opciones={Object.entries(MEDIO).map(([valor, texto]) => ({ valor, texto }))}
        />
      </Columnas>
      <Seleccion
        {...formulario.campo('usuarioId')}
        etiqueta="Su cuenta en Vitae Tech"
        opcional
        pista="Déjalo así si no tiene, como un empleado que sale en una foto."
        vacia="No tiene cuenta, o no lo sé"
        opciones={cuentas.map((c) => ({ valor: c.id, texto: `${c.nombre} (${c.correo})` }))}
      />
    </Formulario>
  )
}
