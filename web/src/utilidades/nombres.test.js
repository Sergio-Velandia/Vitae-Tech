// La app y el PDF llaman igual a los mismos datos. Los nombres están escritos dos veces, en formato.ts y en TextosPdf.cs:
// esta prueba lee el archivo de C# y avisa si uno cambia sin el otro.
// Va en JavaScript porque lee el disco, y los tipos de Node no están en el proyecto.
import fs from 'node:fs'
import { describe, expect, it } from 'vitest'
import {
  NOMBRE_ALMACENAMIENTO,
  NOMBRE_CAMPO,
  NOMBRE_ESTADO,
  NOMBRE_ESTADO_FISICO,
  NOMBRE_ETAPA,
  NOMBRE_EVIDENCIA,
  NOMBRE_TIPO_EQUIPO,
} from './formato.ts'

const textosPdf = fs.readFileSync('../src/VitaeTech.Api/Informes/TextosPdf.cs', 'utf8')

/** Los casos de un `switch` de C#: lo que hay a la izquierda de => y su texto. "_" es el caso por defecto. */
function casos(firma) {
  const cuerpo = textosPdf.split(firma)[1]?.split('};')[0]
  if (!cuerpo) throw new Error(`No está "${firma}" en TextosPdf.cs`)
  return [...cuerpo.matchAll(/^\s*([\w."]+) => "([^"]+)",/gm)].map((caso) => [caso[1], caso[2]])
}

const FRASES_COMUNES = [
  'Datos del equipo', 'Ficha técnica', 'Registrado el', 'En esta empresa desde', 'Lo que busca el cliente', 'Diagnóstico', 'Solución propuesta',
  'Lo que se hizo', 'Por qué se hizo', 'Observación', 'Alta', 'Confirmación', 'Rechazo', 'Baja', 'Traslado', 'Cambio de componente', 'Corrección',
  'Foto agregada', 'Qué corrige', 'Sin servicios todavía', 'La pieza salió de', 'La pieza fue a', 'Cómo llegó',
]

const aSnake = (nombre) => nombre.replace(/(?!^)([A-Z])/g, '_$1').toLowerCase()

describe('los nombres de la app son los del PDF', () => {
  it.each([
    ['Etapa etapa', NOMBRE_ETAPA],
    ['TipoEquipo tipo', NOMBRE_TIPO_EQUIPO],
    ['EstadoEquipo estado', NOMBRE_ESTADO],
    ['TipoAlmacenamiento tipo', NOMBRE_ALMACENAMIENTO],
    ['EstadoFisico estado', NOMBRE_ESTADO_FISICO],
    ['TipoEvidencia tipo', NOMBRE_EVIDENCIA],
  ])('%s', (parametro, enLaApp) => {
    const delPdf = casos(`Nombre(${parametro}) => `)
    const conNombre = Object.fromEntries(delPdf.filter(([caso]) => caso !== '_').map(([caso, texto]) => [aSnake(caso.split('.')[1]), texto]))
    // El caso por defecto de C# es el único valor que no se nombra.
    const faltan = Object.keys(enLaApp).filter((valor) => !(valor in conNombre))
    expect(faltan).toHaveLength(1)
    expect({ ...conNombre, [faltan[0]]: delPdf.find(([caso]) => caso === '_')?.[1] }).toEqual(enLaApp)
  })

  // Lo que se lee en la línea de vida se llama igual en la ficha y en el PDF.
  it('los estados y los títulos de la línea de vida', () => {
    const pdf = ['PdfHistorial', 'PdfOrdenServicio', 'MaquetaPdf', 'TextosPdf'].map((n) => fs.readFileSync(`../src/VitaeTech.Api/Informes/${n}.cs`, 'utf8')).join('\n')
    const carpeta = 'src/componentes/lineaDeVida/'
    const app = [...fs.readdirSync(carpeta).map((a) => carpeta + a), 'src/paginas/FichaEquipo.tsx', 'src/componentes/TarjetaEquipo.tsx', 'src/utilidades/formato.ts']
      .map((a) => fs.readFileSync(a, 'utf8'))
      .join('\n')
    for (const frase of FRASES_COMUNES) {
      expect(pdf, `PDF: ${frase}`).toContain(frase)
      expect(app, `app: ${frase}`).toContain(frase)
    }
    // El sello dice el mismo estado que la app, en mayúsculas.
    expect(pdf).toContain('entregado ? "ENTREGADO" : "EN CURSO"')
    expect(app).toMatch(/[Ee]n curso/)
  })

  it('los campos', () => {
    // "Asignado a" es un dato personal: no sale en el PDF (Ley 1581).
    const { asignadoA: _asignadoA, ...enElPdf } = NOMBRE_CAMPO
    expect(Object.fromEntries(casos('NombreCampo(string clave) => ').map(([clave, texto]) => [clave.replaceAll('"', ''), texto]))).toEqual(enElPdf)
  })
})
