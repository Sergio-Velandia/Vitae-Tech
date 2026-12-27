import { useSearchParams } from 'react-router'
import { pedirSinSesion } from '../api/cliente.ts'
import { ErrorApi } from '../api/errores.ts'
import { rutaPrivacidad } from '../api/privacidad.ts'
import type { Privacidad } from '../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../arranque/EnPagina.tsx'
import { ComoPedirBorrado } from '../componentes/ComoPedirBorrado.tsx'
import { EstadoVacio } from '../componentes/EstadoVacio.tsx'
import { TituloPagina } from '../componentes/Marcos.tsx'
import { TARJETA } from '../componentes/tarjeta.ts'
import { TextoLegal } from '../componentes/TextoLegal.tsx'
import { fecha } from '../utilidades/formato.ts'
import { useConsulta } from '../utilidades/useConsulta.ts'
import { useTitulo } from '../utilidades/useTitulo.ts'

/** Pública: la lee también quien no tiene cuenta. Con ?version=, la que autorizó alguien, con el aviso que leyó. */
export function PaginaPrivacidad() {
  useTitulo('Privacidad')
  const [parametros] = useSearchParams()
  const pedida = Number.parseInt(parametros.get('version') ?? '', 10)
  const anterior = pedida > 0 ? pedida : undefined
  const [consulta, reintentar] = useConsulta<Privacidad>(rutaPrivacidad(anterior), pedirSinSesion)
  return (
    <div className="max-w-2xl">
      <TituloPagina>Privacidad</TituloPagina>
      <div className="mt-4">
        {consulta.estado === 'cargando' && <CargaEnPagina texto="Cargando la política de privacidad" />}
        {consulta.estado === 'error' &&
          (consulta.error instanceof ErrorApi && consulta.error.status === 404 ? (
            <EstadoVacio titulo="Esa versión no existe">
              <p>Abre «Privacidad» al final de la página para leer la vigente.</p>
            </EstadoVacio>
          ) : (
            <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
          ))}
        {consulta.estado === 'lista' && <Contenido privacidad={consulta.datos} conAviso={anterior !== undefined} />}
      </div>
    </div>
  )
}

function Contenido({ privacidad, conAviso }: { privacidad: Privacidad; conAviso: boolean }) {
  return (
    <>
      <p className="text-secundario">
        Versión {privacidad.version}, publicada el {fecha(privacidad.publicadoEn)}.
      </p>
      <div className={`mt-6 p-4 sm:p-6 ${TARJETA}`}>
        <ComoPedirBorrado privacidad={privacidad} nivel={2} />
      </div>
      {conAviso && (
        <section aria-labelledby="aviso-corto" className={`mt-6 p-4 sm:p-6 ${TARJETA}`}>
          <h2 id="aviso-corto" className="mb-3 text-2xl font-semibold">
            Aviso corto
          </h2>
          <TextoLegal nivel={3}>{privacidad.aviso}</TextoLegal>
        </section>
      )}
      <section aria-labelledby="politica" className={`mt-6 p-4 sm:p-6 ${TARJETA}`}>
        <h2 id="politica" className="mb-3 text-2xl font-semibold">
          Política de tratamiento de datos personales
        </h2>
        <TextoLegal nivel={3}>{privacidad.politica}</TextoLegal>
      </section>
    </>
  )
}
