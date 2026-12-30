// Evidencias de un servicio y foto del equipo. El archivo no va al borrador (no cabe en la pestaña); la descripción sí.
import { useEffect, useMemo, useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { rutaFicha, subirEvidencia, subirFoto } from '../../api/equipos.ts'
import type { Equipo, Servicio, TipoEvidencia } from '../../api/tipos.ts'
import { CargaEnPagina, ErrorEnPagina } from '../../arranque/EnPagina.tsx'
import { AreaTexto, CampoArchivo, Opciones } from '../../componentes/Controles.tsx'
import { Formulario } from '../../componentes/Formulario.tsx'
import { NOMBRE_EVIDENCIA, numeroOrden, tamanoArchivo } from '../../utilidades/formato.ts'
import { useConsulta } from '../../utilidades/useConsulta.ts'
import { useFormulario } from '../../utilidades/useFormulario.ts'
import { vigenciaDelEquipo } from './datosDelEquipo.ts'
import { PaginaDeEquipo, type RecargarEquipo } from './PaginaDeEquipo.tsx'

/** El mismo límite que la API (Adjuntos:TamanoMaximoBytes): así no se sube un archivo que va a rechazar. */
export const TAMANO_MAXIMO = 10 * 1024 * 1024

const IMAGENES = ['image/jpeg', 'image/png', 'image/webp']
const DOCUMENTOS = ['application/pdf', 'text/plain']

const ACEPTA: Record<TipoEvidencia, string[]> = {
  foto: IMAGENES,
  captura: IMAGENES,
  resultado_herramienta: DOCUMENTOS,
}

function errorDeArchivo(archivo: File | null, aceptados: string[], queEs: string): string | undefined {
  if (!archivo) return `Elige ${queEs}.`
  if (archivo.size === 0) return 'El archivo está vacío. Elige otro.'
  if (archivo.size > TAMANO_MAXIMO) return `El archivo pesa más de 10 MB (${tamanoArchivo(archivo.size)}). Elige uno más liviano.`
  // El navegador lo deduce por la extensión; la API revisa además el contenido.
  if (archivo.type && !aceptados.includes(archivo.type)) {
    return aceptados === DOCUMENTOS ? 'Ese archivo no es un PDF ni un texto.' : 'Ese archivo no es una imagen JPEG, PNG o WebP.'
  }
  return undefined
}

/** Vista previa de una imagen elegida, con una URL blob: que se libera al cambiarla o al salir. */
function VistaPrevia({ archivo }: { archivo: File | null }) {
  const url = useMemo(() => (archivo && IMAGENES.includes(archivo.type) ? URL.createObjectURL(archivo) : null), [archivo])
  useEffect(() => () => {
    if (url) URL.revokeObjectURL(url)
  }, [url])
  if (!url) return null
  return <img src={url} alt="Vista previa del archivo elegido." className="mt-3 max-h-60 w-auto max-w-full rounded-md" />
}

export function PaginaSubirEvidencia() {
  return (
    <PaginaDeEquipo titulo="Agregar evidencia" soloAdmin>
      {(equipo) => <CargarServicio equipo={equipo} />}
    </PaginaDeEquipo>
  )
}

function CargarServicio({ equipo }: { equipo: Equipo }) {
  const { servicioId = '' } = useParams()
  const [consulta, reintentar] = useConsulta<Servicio>(`/api/servicios/${encodeURIComponent(servicioId)}`)
  if (consulta.estado === 'cargando') return <div className="mt-6"><CargaEnPagina texto="Cargando el servicio" /></div>
  if (consulta.estado === 'error') {
    return (
      <div className="mt-6">
        <ErrorEnPagina error={consulta.error} alReintentar={reintentar} />
      </div>
    )
  }
  return <FormularioEvidencia equipo={equipo} servicio={consulta.datos} />
}

function FormularioEvidencia({ equipo, servicio }: { equipo: Equipo; servicio: Servicio }) {
  const navegar = useNavigate()
  const [archivo, setArchivo] = useState<File | null>(null)
  const formulario = useFormulario({
    borrador: `evidencia:${servicio.id}`,
    inicial: { tipo: '', descripcion: '' },
    validar: (v) => ({
      tipo: v.tipo ? undefined : 'Elige qué tipo de evidencia es.',
      descripcion: v.descripcion.trim().length > 500 ? 'Debe tener como máximo 500 caracteres.' : undefined,
      archivo: v.tipo ? errorDeArchivo(archivo, ACEPTA[v.tipo as TipoEvidencia], 'el archivo') : undefined,
    }),
  })
  const tipo = formulario.valores.tipo as TipoEvidencia | ''

  function elegir(nuevo: File | null) {
    setArchivo(nuevo)
    formulario.setErrores((e) => ({ ...e, archivo: undefined }))
  }

  async function enviar() {
    const listo = await formulario.enviar(async (v) => {
      const datos = new FormData()
      datos.append('tipo', v.tipo)
      if (v.descripcion.trim()) datos.append('descripcion', v.descripcion.trim())
      datos.append('archivo', archivo!)
      await subirEvidencia(servicio.id, datos)
    })
    if (listo) navegar(rutaFicha(equipo), { state: { aviso: `Agregaste la evidencia al servicio N.º ${numeroOrden(servicio.numeroOrden)}.` } })
  }

  return (
    <>
      <p className="mt-6 max-w-prose">
        Servicio N.º {numeroOrden(servicio.numeroOrden)}. El cliente ve la evidencia y su descripción en la ficha. Las
        imágenes se guardan sin los datos ocultos de la cámara (ubicación, fecha, modelo).
      </p>
      <Formulario formulario={formulario} alEnviar={enviar} textoEnviar="Subir evidencia" textoOcupado="Subiendo…" cancelar={rutaFicha(equipo)}>
        <Opciones
          {...formulario.campo('tipo')}
          etiqueta="Tipo de evidencia"
          opciones={(['foto', 'captura', 'resultado_herramienta'] as const).map((valor) => ({ valor, texto: NOMBRE_EVIDENCIA[valor] }))}
        />
        <AreaTexto
          {...formulario.campo('descripcion')}
          etiqueta="Descripción"
          pista="Qué muestra. Por ejemplo, la temperatura antes de limpiar el ventilador."
          opcional
          maxLength={500}
          rows={3}
        />
        <CampoArchivo
          id="archivo"
          etiqueta="Archivo"
          pista={
            tipo === 'resultado_herramienta'
              ? 'PDF o texto, hasta 10 MB.'
              : tipo
                ? 'JPEG, PNG o WebP, hasta 10 MB. En el celular puedes tomar la foto.'
                : 'Elige primero el tipo de evidencia.'
          }
          acepta={tipo ? ACEPTA[tipo].join(',') : [...IMAGENES, ...DOCUMENTOS].join(',')}
          archivo={archivo}
          alCambiar={elegir}
          error={formulario.errores.archivo}
        >
          <VistaPrevia archivo={archivo} />
        </CampoArchivo>
      </Formulario>
    </>
  )
}

export function PaginaSubirFoto() {
  return (
    <PaginaDeEquipo
      titulo="Foto del equipo"
      soloAdmin
      noDisponible={(equipo) =>
        !equipo.ficha
          ? 'Este equipo aún no tiene ficha técnica: la foto va en la ficha.'
          : equipo.estado === 'pendiente' || equipo.estado === 'rechazado'
            ? 'La foto se agrega cuando el equipo está activo.'
            : null
      }
    >
      {(equipo, recargar) => <FormularioFoto equipo={equipo} recargar={recargar} />}
    </PaginaDeEquipo>
  )
}

function FormularioFoto({ equipo, recargar }: { equipo: Equipo; recargar: RecargarEquipo }) {
  const navegar = useNavigate()
  const [archivo, setArchivo] = useState<File | null>(null)
  const formulario = useFormulario({
    borrador: `foto:${equipo.id}`,
    inicial: { motivo: '' },
    vigencia: vigenciaDelEquipo(equipo, recargar, () => ({ motivo: '' })),
    validar: (v) => {
      const motivo = v.motivo.trim()
      return {
        archivo: errorDeArchivo(archivo, IMAGENES, 'la foto'),
        motivo: motivo && (motivo.length < 5 || motivo.length > 500) ? 'Debe tener entre 5 y 500 caracteres.' : undefined,
      }
    },
  })

  async function enviar() {
    const listo = await formulario.enviar(async (v, version) => {
      await subirFoto(equipo, archivo!, v.motivo.trim(), version)
    })
    if (listo) navegar(rutaFicha(equipo), { state: { aviso: equipo.tieneFoto ? 'Cambiaste la foto del equipo.' : 'Agregaste la foto del equipo.' } })
  }

  return (
    <>
      <p className="mt-6 max-w-prose">
        La foto aparece en la ficha. Se guarda reducida y sin los datos ocultos de la cámara.
        {equipo.tieneFoto && ' La foto anterior no se borra: queda en la línea de vida.'}
      </p>
      <Formulario
        formulario={formulario}
        alEnviar={enviar}
        textoEnviar={equipo.tieneFoto ? 'Cambiar foto' : 'Agregar foto'}
        textoOcupado="Subiendo…"
        cancelar={rutaFicha(equipo)}
      >
        <CampoArchivo
          id="archivo"
          etiqueta="Foto"
          pista="JPEG, PNG o WebP, hasta 10 MB. En el celular puedes tomarla con la cámara."
          acepta={IMAGENES.join(',')}
          archivo={archivo}
          alCambiar={(nuevo) => {
            setArchivo(nuevo)
            formulario.setErrores((e) => ({ ...e, archivo: undefined }))
          }}
          error={formulario.errores.archivo}
        >
          <VistaPrevia archivo={archivo} />
        </CampoArchivo>
        {equipo.tieneFoto && (
          <AreaTexto {...formulario.campo('motivo')} etiqueta="Por qué la cambias" opcional maxLength={500} rows={3} />
        )}
      </Formulario>
    </>
  )
}
