// Las fotos y los archivos de un equipo, para que una persona los mire: la búsqueda no lee lo que hay dentro.
import { useState, type FormEvent } from 'react'
import { pedir, pedirArchivo } from '../../../api/cliente.ts'
import { ErrorApi } from '../../../api/errores.ts'
import { borrarArchivo, rutaArchivo, rutaArchivos } from '../../../api/supresiones.ts'
import type { ArchivoDeEquipo } from '../../../api/tipos.ts'
import { Aviso } from '../../../componentes/Aviso.tsx'
import { Boton } from '../../../componentes/Boton.tsx'
import { Campo } from '../../../componentes/Campo.tsx'
import { ImagenProtegida } from '../../../componentes/ImagenProtegida.tsx'
import { fecha, numeroOrden, tamanoArchivo } from '../../../utilidades/formato.ts'
import { guardarArchivo } from '../../../utilidades/guardarArchivo.ts'
import { useArchivo } from '../../../utilidades/useArchivo.ts'
import { mensajeDeFallo } from '../usuarios/comun.ts'
import { cuantos } from './comun.ts'
import { ConfirmarBorrado } from './ConfirmarBorrado.tsx'

interface Props {
  solicitudId: string
  alBorrar: (hecho: string) => Promise<void>
}

export function ArchivosDeUnEquipo({ solicitudId, alBorrar }: Props) {
  const [codigo, setCodigo] = useState('')
  const [error, setError] = useState<string | undefined>()
  const [ocupado, setOcupado] = useState(false)
  const [visto, setVisto] = useState<{ codigo: string; archivos: ArchivoDeEquipo[] } | null>(null)

  const traer = async (de: string) => setVisto({ codigo: de, archivos: await pedir<ArchivoDeEquipo[]>(rutaArchivos(solicitudId, de)) })

  async function alEnviar(evento: FormEvent) {
    evento.preventDefault()
    if (ocupado) return
    const de = codigo.trim().toUpperCase()
    setError(de ? undefined : 'Escribe el código del equipo.')
    if (!de) return document.getElementById('codigo-equipo')?.focus()
    setOcupado(true)
    setVisto(null)
    try {
      await traer(de)
    } catch (fallo) {
      setError(fallo instanceof ErrorApi && fallo.status === 404 ? 'No existe un equipo con ese código.' : (mensajeDeFallo(fallo, 'cargaron los archivos') ?? undefined))
    }
    setOcupado(false)
  }

  return (
    <>
      <p className="text-secundario">La búsqueda no ve lo que hay dentro de una foto, un PDF o un TXT. Ábrelos y borra los que muestren a la persona o su nombre.</p>
      <form noValidate onSubmit={(evento) => void alEnviar(evento)} className="mt-3 space-y-3">
        <Campo
          id="codigo-equipo"
          etiqueta="Código del equipo"
          pista="El de su etiqueta, como VT-7K3M9QPA."
          valor={codigo}
          alCambiar={setCodigo}
          error={error}
          maxLength={20}
          autoComplete="off"
          autoCapitalize="characters"
          spellCheck={false}
        />
        <Boton type="submit" variante="secundario" ocupado={ocupado} textoOcupado="Cargando…">
          Ver sus archivos
        </Boton>
      </form>
      <p aria-live="polite" className="mt-5 empty:hidden">
        {visto &&
          (visto.archivos.length === 0
            ? `${visto.codigo} no tiene fotos ni archivos.`
            : `${visto.codigo} tiene ${cuantos(visto.archivos.length, 'archivo', 'archivos')}, contando las fotos anteriores.`)}
      </p>
      {visto && visto.archivos.length > 0 && (
        <ul className="mt-3 grid gap-3">
          {visto.archivos.map((archivo) => (
            <Archivo
              key={archivo.id}
              archivo={archivo}
              ruta={rutaArchivo(solicitudId, archivo.id)}
              alBorrar={async () => {
                await borrarArchivo(solicitudId, archivo.id)
                await alBorrar('Borraste el archivo. En su lugar queda una imagen que lo dice.')
                await traer(visto.codigo)
              }}
            />
          ))}
        </ul>
      )}
    </>
  )
}

const TIPO: Record<string, string> = { 'image/jpeg': 'Imagen', 'image/png': 'Imagen', 'application/pdf': 'PDF', 'text/plain': 'TXT' }

function Archivo({ archivo, ruta, alBorrar }: { archivo: ArchivoDeEquipo; ruta: string; alBorrar: () => Promise<void> }) {
  const [viendo, setViendo] = useState(false)
  const [borrando, setBorrando] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const titulo =
    archivo.numeroOrden !== null
      ? (archivo.descripcion ?? `Evidencia del servicio N.º ${numeroOrden(archivo.numeroOrden)}`)
      : archivo.esFotoActual
        ? 'Foto actual del equipo'
        : 'Foto anterior del equipo'
  const esImagen = archivo.tipoContenido.startsWith('image/')

  async function descargar() {
    setError(null)
    try {
      guardarArchivo(await pedirArchivo(ruta), `archivo-${archivo.id}`)
    } catch (fallo) {
      setError(mensajeDeFallo(fallo, 'descargó el archivo'))
    }
  }

  return (
    <li className="rounded-md border border-borde/50 p-4">
      <p className="font-semibold break-words">{titulo}</p>
      <p className="text-sm text-secundario">
        {TIPO[archivo.tipoContenido] ?? 'Archivo'}, {tamanoArchivo(archivo.tamano)}. Subido el {fecha(archivo.creadoEn)}. {archivo.empresa}.
      </p>
      {archivo.borrado ? (
        <p className="mt-2">Ya se borró: en su lugar hay una imagen que lo dice.</p>
      ) : (
        <>
          <div className="mt-3 flex flex-wrap gap-3">
            {esImagen ? (
              <Boton variante="secundario" aria-expanded={viendo} onClick={() => setViendo((v) => !v)}>
                {viendo ? 'Ocultar imagen' : 'Ver imagen'}
              </Boton>
            ) : (
              <Boton variante="secundario" onClick={() => void descargar()}>
                Descargar para revisarlo
              </Boton>
            )}
            <Boton variante="secundario" aria-expanded={borrando} onClick={() => setBorrando((v) => !v)}>
              {borrando ? 'No borrarlo' : 'Borrar este archivo'}
            </Boton>
          </div>
          <Aviso>{error}</Aviso>
          {viendo && <Vista ruta={ruta} alt={titulo} />}
          {borrando && (
            <ConfirmarBorrado id={`confirmar-${archivo.id}`} boton="Borrar el archivo" accion="borró el archivo" alConfirmar={alBorrar}>
              Se borra completo, no una parte, y entiendo que no se puede deshacer.
            </ConfirmarBorrado>
          )}
        </>
      )}
    </li>
  )
}

function Vista({ ruta, alt }: { ruta: string; alt: string }) {
  return (
    <div className="mt-3">
      <ImagenProtegida
        archivo={useArchivo(ruta)}
        alt={alt}
        cargando="Cargando la imagen…"
        fallo="No se pudo cargar la imagen. Vuelve a intentarlo."
        className="max-h-80 w-auto max-w-full rounded-md"
      />
    </div>
  )
}
