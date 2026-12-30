// Los tres pasos de los datos de un equipo: identificación, ficha técnica y más datos.
import type { ReactNode } from 'react'
import type { TipoEquipo } from '../../api/tipos.ts'
import { Campo } from '../../componentes/Campo.tsx'
import { CampoFecha } from '../../componentes/CampoFecha.tsx'
import { Columnas } from '../../componentes/Columnas.tsx'
import { AreaTexto, Opciones, Seleccion } from '../../componentes/Controles.tsx'
import { CampoComparado } from '../../componentes/TextoComparado.tsx'
import { NOMBRE_ALMACENAMIENTO, NOMBRE_ESTADO_FISICO, NOMBRE_TIPO_EQUIPO } from '../../utilidades/formato.ts'
import { hoyEnColombia } from '../../utilidades/fechas.ts'
import type { PropsDeCampo } from '../../utilidades/useFormulario.ts'
import { CORTO, LARGO, type CampoCambiado, type CampoEquipo } from './datosDelEquipo.ts'

type C = (nombre: CampoEquipo) => PropsDeCampo

/** Lo que se le pide al cliente: lo que se ve por fuera del equipo. Si no encuentra el serial, sigue sin él. */
export function IdentificacionDelCliente({ c, antes }: { c: (nombre: 'tipo' | 'marca' | 'modelo' | 'serial') => PropsDeCampo; antes: ReactNode }) {
  return (
    <>
      {antes}
      <Tipo {...c('tipo')} />
      <Columnas>
        <Campo {...c('marca')} etiqueta="Marca" maxLength={100} autoComplete="off" />
        <Campo {...c('modelo')} etiqueta="Modelo" maxLength={100} autoComplete="off" />
        <Campo
          {...c('serial')}
          etiqueta="Serial"
          pista="Está en la etiqueta del fabricante, debajo o detrás del equipo. Si no lo encuentras, sigue sin él."
          opcional
          maxLength={100}
          autoComplete="off"
          spellCheck={false}
          className="font-mono"
        />
      </Columnas>
    </>
  )
}

function Tipo(props: PropsDeCampo) {
  return (
    <Opciones
      {...props}
      etiqueta="Tipo de equipo"
      opciones={(Object.entries(NOMBRE_TIPO_EQUIPO) as [TipoEquipo, string][]).map(([valor, texto]) => ({ valor, texto }))}
    />
  )
}

export function PasoIdentificacion({ c, antes }: { c: C; antes?: ReactNode }) {
  return (
    <>
      {antes}
      <Tipo {...c('tipo')} />
      <Columnas>
        <Campo {...c('marca')} etiqueta="Marca" maxLength={100} autoComplete="off" />
        <Campo {...c('modelo')} etiqueta="Modelo" maxLength={100} autoComplete="off" />
        <Campo
          {...c('serial')}
          etiqueta="Serial"
          pista="Está en la etiqueta del fabricante, debajo o detrás del equipo."
          maxLength={100}
          autoComplete="off"
          spellCheck={false}
          className="font-mono"
        />
        <Campo
          {...c('codigoInterno')}
          etiqueta="Código interno"
          pista="Solo si no tiene serial visible."
          opcional
          maxLength={100}
          autoComplete="off"
          spellCheck={false}
        />
      </Columnas>
    </>
  )
}

export function PasoFicha({ c }: { c: C }) {
  return (
    <>
      <p className="max-w-prose text-secundario">Nunca escribas claves de licencia ni contraseñas: Vitae Tech no las guarda.</p>
      <Columnas>
        <Campo {...c('procesador')} etiqueta="Procesador" maxLength={CORTO} />
        <Campo {...c('ramGb')} etiqueta="Memoria RAM en GB" inputMode="numeric" maxLength={4} />
        <Seleccion
          {...c('almacenamientoTipo')}
          etiqueta="Tipo de almacenamiento"
          vacia="Elige el tipo"
          opciones={Object.entries(NOMBRE_ALMACENAMIENTO).map(([valor, texto]) => ({ valor, texto }))}
        />
        <Campo {...c('almacenamientoGb')} etiqueta="Almacenamiento en GB" inputMode="numeric" maxLength={7} />
        <Campo {...c('sistemaOperativo')} etiqueta="Sistema operativo" maxLength={CORTO} />
        <Campo {...c('versionSo')} etiqueta="Versión del sistema" pista="Por ejemplo, 24H2." maxLength={CORTO} />
        <Campo {...c('usoPrincipal')} etiqueta="Uso principal" pista="Por ejemplo, contabilidad o recepción." maxLength={CORTO} />
        <Campo {...c('asignadoA')} etiqueta="Asignado a" pista="El área o el cargo; mejor que el nombre de una persona." maxLength={CORTO} />
      </Columnas>
    </>
  )
}

export function PasoMasDatos({ c, despues }: { c: C; despues?: ReactNode }) {
  return (
    <>
      <p className="max-w-prose text-secundario">Todo es opcional: completa lo que sepas.</p>
      <Columnas>
        <CampoFecha {...c('fechaCompra')} etiqueta="Fecha de compra" opcional max={hoyEnColombia()} />
        <CampoFecha {...c('garantiaHasta')} etiqueta="Garantía hasta" opcional />
        <Seleccion
          {...c('estadoFisico')}
          etiqueta="Estado físico"
          opcional
          vacia="Sin dato"
          opciones={Object.entries(NOMBRE_ESTADO_FISICO).map(([valor, texto]) => ({ valor, texto }))}
        />
        <Seleccion
          {...c('licenciasAlDia')}
          etiqueta="Licencias al día"
          opcional
          vacia="Sin dato"
          opciones={[
            { valor: 'si', texto: 'Sí' },
            { valor: 'no', texto: 'No' },
          ]}
        />
        <Campo {...c('ubicacion')} etiqueta="Ubicación" opcional maxLength={CORTO} />
        <Campo {...c('horarioUso')} etiqueta="Horario de uso" opcional maxLength={CORTO} />
        <Campo {...c('placaBase')} etiqueta="Placa base" opcional maxLength={CORTO} />
        <Campo {...c('grafica')} etiqueta="Gráfica" opcional maxLength={CORTO} />
        <Campo {...c('fuente')} etiqueta="Fuente de poder" opcional maxLength={CORTO} />
        <Campo {...c('red')} etiqueta="Red" opcional maxLength={CORTO} />
        <Campo {...c('antivirus')} etiqueta="Antivirus" opcional maxLength={CORTO} />
      </Columnas>
      <AreaTexto {...c('perifericos')} etiqueta="Periféricos" opcional maxLength={LARGO} rows={2} />
      <AreaTexto {...c('softwarePrincipal')} etiqueta="Software principal" opcional maxLength={LARGO} rows={2} />
      {despues}
    </>
  )
}

/** Lo que cambia, campo por campo, con lo que salió y lo que entró resaltado. */
export function ListaDeCambios({ cambios, titulo }: { cambios: CampoCambiado[]; titulo: string }) {
  return (
    <section aria-label={titulo}>
      <h3 className="text-lg font-semibold">{titulo}</h3>
      <dl className="mt-3 grid gap-3">
        {cambios.map((cambio) => (
          <CampoComparado key={cambio.clave} nombre={cambio.nombre} antes={cambio.antes} ahora={cambio.ahora} />
        ))}
      </dl>
    </section>
  )
}
