// Convierte a trazos los textos fijos de la etiqueta de activo ("Vitae Tech", "Activo inventariado") con
// Instrument Sans, para no incrustar esa fuente en cada etiqueta. Sin dependencias: solo Node (Brotli viene incluido).
// Lee el woff2 que ya usa Swagger y escribe el archivo C# con los trazos. Se ejecuta una sola vez, o si cambian los
// textos o la fuente:
//   node docs/etiqueta/generar-trazos.js
'use strict';
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const raiz = path.join(__dirname, '..', '..');
const rutaFuente = path.join(raiz, 'src', 'VitaeTech.Api', 'wwwroot', 'swagger-ui', 'fuentes', 'instrument-sans.woff2');
const rutaSalida = path.join(raiz, 'src', 'VitaeTech.Api', 'Inventario', 'TrazosEtiqueta.cs');
const textos = { VitaeTech: 'Vitae Tech', ActivoInventariado: 'Activo inventariado' };

// ---------- WOFF2: directorio de tablas y descompresión ----------
const woff = fs.readFileSync(rutaFuente);
if (woff.toString('latin1', 0, 4) !== 'wOF2') throw new Error('No es un archivo WOFF2');
const etiquetasConocidas = ['cmap', 'head', 'hhea', 'hmtx', 'maxp', 'name', 'OS/2', 'post', 'cvt ', 'fpgm', 'glyf', 'loca',
  'prep', 'CFF ', 'VORG', 'EBDT', 'EBLC', 'gasp', 'hdmx', 'kern', 'LTSH', 'PCLT', 'VDMX', 'vhea', 'vmtx', 'BASE', 'GDEF',
  'GPOS', 'GSUB', 'EBSC', 'JSTF', 'MATH', 'CBDT', 'CBLC', 'COLR', 'CPAL', 'SVG ', 'sbix', 'acnt', 'avar', 'bdat', 'bloc',
  'bsln', 'cvar', 'fdsc', 'feat', 'fmtx', 'fvar', 'gvar', 'hsty', 'just', 'lcar', 'mort', 'morx', 'opbd', 'prop', 'trak',
  'Zapf', 'Silf', 'Glat', 'Gloc', 'Feat', 'Sill'];
let pos = 48;
const base128 = () => {
  let valor = 0;
  for (let i = 0; i < 5; i++) {
    const d = woff[pos++];
    valor = (valor * 128) + (d & 0x7f);
    if (!(d & 0x80)) return valor;
  }
  throw new Error('UIntBase128 inválido');
};
const numTablas = woff.readUInt16BE(12);
const tamanoComprimido = woff.readUInt32BE(20);
const directorio = [];
for (let i = 0; i < numTablas; i++) {
  const banderas = woff[pos++];
  let etiqueta = etiquetasConocidas[banderas & 0x3f];
  if ((banderas & 0x3f) === 63) { etiqueta = woff.toString('latin1', pos, pos + 4); pos += 4; }
  const version = banderas >> 6;
  const largoOriginal = base128();
  const transformada = (etiqueta === 'glyf' || etiqueta === 'loca') ? version === 0 : version !== 0;
  const largo = transformada ? base128() : largoOriginal;
  directorio.push({ etiqueta, transformada, largo });
}
const datos = zlib.brotliDecompressSync(woff.subarray(pos, pos + tamanoComprimido));
const tabla = {};
let desplazamiento = 0;
for (const t of directorio) {
  tabla[t.etiqueta] = { inicio: desplazamiento, transformada: t.transformada };
  desplazamiento += t.largo;
}
if (tabla.hmtx.transformada) throw new Error('hmtx transformada: no soportado');

const u8 = (o) => datos[o];
const i8 = (o) => datos.readInt8(o);
const u16 = (o) => datos.readUInt16BE(o);
const i16 = (o) => datos.readInt16BE(o);
const u32 = (o) => datos.readUInt32BE(o);

const unidadesEm = u16(tabla.head.inicio + 18);
const numMetricas = u16(tabla.hhea.inicio + 34);
const avance = (g) => u16(tabla.hmtx.inicio + 4 * Math.min(g, numMetricas - 1));

// Instancia por defecto de la fuente variable (la que guarda glyf).
if (tabla.fvar) {
  const f = tabla.fvar.inicio;
  const ejes = u16(f + 8), tamanoEje = u16(f + 10), inicioEjes = f + u16(f + 4);
  for (let i = 0; i < ejes; i++) {
    const e = inicioEjes + i * tamanoEje;
    console.log(`Eje ${datos.toString('latin1', e, e + 4)}: por defecto ${i32Fijo(e + 8)}`);
  }
}
function i32Fijo(o) { return datos.readInt32BE(o) / 65536; }

// ---------- cmap formato 4 (plataforma 3, codificación 1) ----------
let sub = null;
for (let i = 0, n = u16(tabla.cmap.inicio + 2); i < n; i++) {
  const r = tabla.cmap.inicio + 4 + i * 8;
  if (u16(r) === 3 && u16(r + 2) === 1) sub = tabla.cmap.inicio + u32(r + 4);
}
if (sub === null || u16(sub) !== 4) throw new Error('No hay cmap 3/1 formato 4');
const segX2 = u16(sub + 6);
const glifoDe = (cp) => {
  const fines = sub + 14, inicios = fines + segX2 + 2, deltas = inicios + segX2, offs = deltas + segX2;
  for (let s = 0; s < segX2 / 2; s++) {
    const fin = u16(fines + s * 2), ini = u16(inicios + s * 2);
    if (cp > fin) continue;
    if (cp < ini) return 0;
    const delta = i16(deltas + s * 2), ro = u16(offs + s * 2);
    if (ro === 0) return (cp + delta) & 0xffff;
    const g = u16(offs + s * 2 + ro + (cp - ini) * 2);
    return g === 0 ? 0 : (g + delta) & 0xffff;
  }
  return 0;
};

// ---------- glyf transformada (WOFF2, sección 5.1) ----------
if (!tabla.glyf.transformada) throw new Error('Se esperaba glyf transformada');
const g0 = tabla.glyf.inicio;
const numGlifos = u16(g0 + 4);
const tamanos = [];
for (let i = 0; i < 7; i++) tamanos.push(u32(g0 + 8 + i * 4));
const flujos = {};
let p = g0 + 36;
for (const [i, nombre] of ['nContornos', 'nPuntos', 'banderas', 'glifo', 'compuesto', 'caja', 'instrucciones'].entries()) {
  flujos[nombre] = p;
  p += tamanos[i];
}
const leer255 = (nombre) => {
  const c = u8(flujos[nombre]++);
  if (c === 253) { const v = u16(flujos[nombre]); flujos[nombre] += 2; return v; }
  if (c === 255) return u8(flujos[nombre]++) + 253;
  if (c === 254) return u8(flujos[nombre]++) + 506;
  return c;
};
const conSigno = (bandera, valor) => (bandera & 1) ? valor : -valor;

const glifos = [];
for (let g = 0; g < numGlifos; g++) {
  const nContornos = i16(flujos.nContornos); flujos.nContornos += 2;
  if (nContornos === 0) { glifos.push({ contornos: [] }); continue; }
  if (nContornos > 0) {
    const puntosPorContorno = [];
    for (let c = 0; c < nContornos; c++) puntosPorContorno.push(leer255('nPuntos'));
    const contornos = [];
    let x = 0, y = 0;
    for (const n of puntosPorContorno) {
      const contorno = [];
      for (let k = 0; k < n; k++) {
        let b = u8(flujos.banderas++);
        const enCurva = !(b >> 7);
        b &= 0x7f;
        const o = flujos.glifo;
        let dx, dy, bytes;
        if (b < 10) { dx = 0; dy = conSigno(b, ((b & 14) << 7) + u8(o)); bytes = 1; }
        else if (b < 20) { dx = conSigno(b, (((b - 10) & 14) << 7) + u8(o)); dy = 0; bytes = 1; }
        else if (b < 84) {
          const b0 = b - 20, b1 = u8(o);
          dx = conSigno(b, 1 + (b0 & 0x30) + (b1 >> 4));
          dy = conSigno(b >> 1, 1 + ((b0 & 0x0c) << 2) + (b1 & 0x0f));
          bytes = 1;
        } else if (b < 120) {
          const b0 = b - 84;
          dx = conSigno(b, 1 + (Math.floor(b0 / 12) << 8) + u8(o));
          dy = conSigno(b >> 1, 1 + (((b0 % 12) >> 2) << 8) + u8(o + 1));
          bytes = 2;
        } else if (b < 124) {
          const b2 = u8(o + 1);
          dx = conSigno(b, (u8(o) << 4) + (b2 >> 4));
          dy = conSigno(b >> 1, ((b2 & 0x0f) << 8) + u8(o + 2));
          bytes = 3;
        } else {
          dx = conSigno(b, (u8(o) << 8) + u8(o + 1));
          dy = conSigno(b >> 1, (u8(o + 2) << 8) + u8(o + 3));
          bytes = 4;
        }
        flujos.glifo += bytes;
        x += dx; y += dy;
        contorno.push({ x, y, on: enCurva });
      }
      contornos.push(contorno);
    }
    flujos.instrucciones += leer255('glifo');
    glifos.push({ contornos });
  } else {
    const componentes = [];
    let mas = true, conInstrucciones = false;
    while (mas) {
      const o = flujos.compuesto;
      const banderas = u16(o), indice = u16(o + 2);
      let q = o + 4, dx, dy;
      if (banderas & 0x0001) { dx = i16(q); dy = i16(q + 2); q += 4; } else { dx = i8(q); dy = i8(q + 1); q += 2; }
      if (!(banderas & 0x0002)) throw new Error('Componente con puntos de anclaje: no soportado');
      let m = [1, 0, 0, 1];
      const f2 = (o2) => i16(o2) / 16384;
      if (banderas & 0x0008) { const s = f2(q); m = [s, 0, 0, s]; q += 2; }
      else if (banderas & 0x0040) { m = [f2(q), 0, 0, f2(q + 2)]; q += 4; }
      else if (banderas & 0x0080) { m = [f2(q), f2(q + 2), f2(q + 4), f2(q + 6)]; q += 8; }
      componentes.push({ indice, dx, dy, m });
      if (banderas & 0x0100) conInstrucciones = true;
      mas = (banderas & 0x0020) !== 0;
      flujos.compuesto = q;
    }
    if (conInstrucciones) flujos.instrucciones += leer255('glifo');
    glifos.push({ componentes });
  }
}

const contornosDe = (g) => {
  const glifo = glifos[g];
  if (!glifo.componentes) return glifo.contornos;
  return glifo.componentes.flatMap(({ indice, dx, dy, m }) => contornosDe(indice).map((c) => c.map((pt) => ({
    x: m[0] * pt.x + m[2] * pt.y + dx, y: m[1] * pt.x + m[3] * pt.y + dy, on: pt.on,
  }))));
};

// ---------- Contornos cuadráticos a trazos SVG ----------
const escala = 1000 / unidadesEm;
const n = (v) => Math.round(v * escala);
function trazo(texto) {
  let x0 = 0;
  const partes = [];
  for (const ch of texto) {
    const g = glifoDe(ch.codePointAt(0));
    if (g === 0 && ch !== ' ') throw new Error(`La fuente no tiene el carácter "${ch}"`);
    for (const c of contornosDe(g)) {
      if (c.length === 0) continue;
      const pts = c.map((pt) => ({ ...pt, x: pt.x + x0 }));
      // Empieza en un punto sobre la curva (o en el punto medio de dos de control).
      let ini = pts.findIndex((pt) => pt.on);
      let inicio;
      if (ini === -1) { inicio = { x: (pts[0].x + pts[1].x) / 2, y: (pts[0].y + pts[1].y) / 2 }; ini = 0; }
      else { inicio = pts[ini]; ini += 1; }
      let d = `M${n(inicio.x)} ${n(inicio.y)}`;
      let control = null;
      for (let k = 0; k < pts.length; k++) {
        const pt = pts[(ini + k) % pts.length];
        if (pt.on) {
          d += control ? `Q${n(control.x)} ${n(control.y)} ${n(pt.x)} ${n(pt.y)}` : `L${n(pt.x)} ${n(pt.y)}`;
          control = null;
        } else if (control) {
          const medio = { x: (control.x + pt.x) / 2, y: (control.y + pt.y) / 2 };
          d += `Q${n(control.x)} ${n(control.y)} ${n(medio.x)} ${n(medio.y)}`;
          control = pt;
        } else {
          control = pt;
        }
      }
      if (control) d += `Q${n(control.x)} ${n(control.y)} ${n(inicio.x)} ${n(inicio.y)}`;
      partes.push(d + 'Z');
    }
    x0 += avance(g);
  }
  return { d: partes.join(''), ancho: n(x0) };
}

const lineas = [
  '// <auto-generated>',
  '// Generado por docs/etiqueta/generar-trazos.js a partir de Instrument Sans (licencia OFL, ver',
  '// wwwroot/swagger-ui/fuentes/OFL-InstrumentSans.txt). No se edita a mano: cambia el script y vuelve a ejecutarlo.',
  '// </auto-generated>',
  'namespace VitaeTech.Api.Inventario;',
  '',
  '/// <summary>',
  '/// Textos fijos de la etiqueta de activo convertidos a trazos: 1000 unidades por em, eje Y hacia arriba y origen en',
  '/// la línea base. Así la etiqueta no necesita incrustar Instrument Sans.',
  '/// </summary>',
  'internal static class TrazosEtiqueta',
  '{',
];
for (const [nombre, texto] of Object.entries(textos)) {
  const { d, ancho } = trazo(texto);
  lineas.push(`    /// <summary>"${texto}".</summary>`);
  lineas.push(`    public const string ${nombre} = "${d}";`);
  lineas.push('');
  lineas.push(`    /// <summary>Ancho de "${texto}" en unidades (1000 por em).</summary>`);
  lineas.push(`    public const int Ancho${nombre} = ${ancho};`);
  lineas.push('');
  console.log(`${texto}: ${d.length} caracteres de trazo, ancho ${ancho}`);
}
lineas.pop();
lineas.push('}', '');
fs.writeFileSync(rutaSalida, lineas.join('\n'));
console.log(`Escrito ${path.relative(raiz, rutaSalida)}`);
