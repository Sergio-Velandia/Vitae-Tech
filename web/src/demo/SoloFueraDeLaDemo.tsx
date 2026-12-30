import { Outlet, useParams } from 'react-router'
import { rutaFicha } from '../api/equipos.ts'
import { Aviso } from '../componentes/Aviso.tsx'
import { EnlaceBoton } from '../componentes/Boton.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { useTitulo } from '../utilidades/useTitulo.ts'
import { ES_DEMO } from './modo.ts'

/** Los formularios que la API rechaza en la demo: se dice antes de llenarlos, no después. */
export function SoloFueraDeLaDemo() {
  return ES_DEMO ? <NoDisponible /> : <Outlet />
}

function NoDisponible() {
  useTitulo('No disponible en la demo')
  const { codigo } = useParams()
  return (
    <>
      <TituloPagina>No disponible en la demo</TituloPagina>
      <p className="mt-3 max-w-prose text-secundario">
        En la demo no se suben archivos ni se cambian cuentas, empresas o solicitudes de borrado, porque la usan varias personas a la vez. Lo
        demás lo puedes probar: registrar un equipo, atender un servicio, corregir un dato o trasladar un equipo.
      </p>
      <EnlaceBoton a={codigo ? rutaFicha({ codigoQr: codigo }) : '/equipos'} className="mt-6">
        {codigo ? 'Volver al equipo' : 'Ver los equipos'}
      </EnlaceBoton>
    </>
  )
}

/** En lo que sí se puede mirar pero no cambiar. */
export function AvisoSoloLectura() {
  if (!ES_DEMO) return null
  return (
    <div className="mt-6">
      <Aviso tipo="informacion">En la demo, la administración es solo para mirar: no se guardan cambios.</Aviso>
    </div>
  )
}
