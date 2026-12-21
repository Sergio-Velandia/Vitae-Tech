// Genera el banner del README (voz del sistema, concepto C) con el texto convertido a trazos.
// Sin dependencias: solo Node. El banner es la fuente de verdad del progreso: al cerrar una fase,
// actualiza `version`, `fases` y `detalle` aquí y vuelve a ejecutar:
//   node docs/banner/generar.js
'use strict';
const fs = require('fs');
const path = require('path');
const rutaFuente = process.argv[2] ?? path.join(__dirname, 'VT323-Regular.ttf');
const rutaSalida = process.argv[3] ?? path.join(__dirname, '..', 'img', 'banner.svg');
const buf = fs.readFileSync(rutaFuente);

const u16 = (o) => buf.readUInt16BE(o);
const i16 = (o) => buf.readInt16BE(o);
const u32 = (o) => buf.readUInt32BE(o);

const tablas = {};
for (let i = 0, n = u16(4); i < n; i++) {
  const r = 12 + i * 16;
  tablas[buf.toString('latin1', r, r + 4)] = u32(r + 8);
}
const unidadesEm = u16(tablas.head + 18);
const formatoLoca = i16(tablas.head + 50);
const numGlifos = u16(tablas.maxp + 4);
const numMetricas = u16(tablas.hhea + 34);

const avance = (g) => u16(tablas.hmtx + 4 * Math.min(g, numMetricas - 1));
const loca = (g) => formatoLoca === 0 ? u16(tablas.loca + g * 2) * 2 : u32(tablas.loca + g * 4);

// cmap formato 4 (plataforma 3, codificación 1)
let sub = null;
for (let i = 0, n = u16(tablas.cmap + 2); i < n; i++) {
  const r = tablas.cmap + 4 + i * 8;
  if (u16(r) === 3 && u16(r + 2) === 1) sub = tablas.cmap + u32(r + 4);
}
if (sub === null || u16(sub) !== 4) throw new Error('No hay cmap 3/1 formato 4');
const segX2 = u16(sub + 6);
const glifoDe = (cp) => {
  const ends = sub + 14, starts = ends + segX2 + 2, deltas = starts + segX2, offs = deltas + segX2;
  for (let s = 0; s < segX2 / 2; s++) {
    const fin = u16(ends + s * 2), ini = u16(starts + s * 2);
    if (cp > fin) continue;
    if (cp < ini) return 0;
    const delta = i16(deltas + s * 2), ro = u16(offs + s * 2);
    if (ro === 0) return (cp + delta) & 0xffff;
    const g = u16(offs + s * 2 + ro + (cp - ini) * 2);
    return g === 0 ? 0 : (g + delta) & 0xffff;
  }
  return 0;
};

// Contornos de un glifo como listas de puntos {x, y, on}
function contornos(g) {
  if (g >= numGlifos) return [];
  const ini = tablas.glyf + loca(g), fin = tablas.glyf + loca(g + 1);
  if (ini === fin) return [];
  const nc = i16(ini);
  if (nc < 0) {
    const res = [];
    let p = ini + 10, mas = true;
    while (mas) {
      const flags = u16(p), hijo = u16(p + 2);
      p += 4;
      let dx, dy;
      if (flags & 1) { dx = i16(p); dy = i16(p + 2); p += 4; } else { dx = buf.readInt8(p); dy = buf.readInt8(p + 1); p += 2; }
      if (flags & 8) p += 2; else if (flags & 0x40) p += 4; else if (flags & 0x80) p += 8;
      for (const c of contornos(hijo)) res.push(c.map((pt) => ({ x: pt.x + dx, y: pt.y + dy, on: pt.on })));
      mas = (flags & 0x20) !== 0;
    }
    return res;
  }
  const finesContorno = [];
  for (let i = 0; i < nc; i++) finesContorno.push(u16(ini + 10 + i * 2));
  const nPuntos = finesContorno[nc - 1] + 1;
  let p = ini + 10 + nc * 2;
  p += 2 + u16(p);
  const flags = [];
  while (flags.length < nPuntos) {
    const f = buf[p++];
    flags.push(f);
    if (f & 8) { let r = buf[p++]; while (r--) flags.push(f); }
  }
  const leer = (corto, igual) => {
    const vals = []; let v = 0;
    for (const f of flags) {
      if (f & corto) { const d = buf[p++]; v += (f & igual) ? d : -d; }
      else if (!(f & igual)) { v += i16(p); p += 2; }
      vals.push(v);
    }
    return vals;
  };
  const xs = leer(2, 16), ys = leer(4, 32);
  const res = []; let k = 0;
  for (const finC of finesContorno) {
    const c = [];
    for (; k <= finC; k++) c.push({ x: xs[k], y: ys[k], on: (flags[k] & 1) === 1 });
    res.push(c);
  }
  return res;
}

const n = (v) => Math.round(v * 10) / 10;
function trazoGlifo(g, x0, base, escala) {
  const X = (x) => n(x0 + x * escala), Y = (y) => n(base - y * escala);
  let d = '', cx = 0, cy = 0;
  const linea = (x, y) => {
    const dx = n(x - cx), dy = n(y - cy);
    if (dx === 0 && dy === 0) return;
    d += dy === 0 ? `h${dx}` : dx === 0 ? `v${dy}` : `l${dx} ${dy}`;
    cx = x; cy = y;
  };
  for (const c of contornos(g)) {
    if (!c.length) continue;
    const inicio = c.findIndex((pt) => pt.on);
    let pts;
    if (inicio === -1) {
      const a = c[0], b = c[1 % c.length];
      pts = [{ x: (a.x + b.x) / 2, y: (a.y + b.y) / 2, on: true }, ...c.slice(1), c[0]];
    } else pts = [...c.slice(inicio), ...c.slice(0, inicio)];
    cx = X(pts[0].x); cy = Y(pts[0].y);
    d += `M${cx} ${cy}`;
    for (let i = 1; i <= pts.length; i++) {
      const pt = pts[i % pts.length];
      if (pt.on) { if (i < pts.length) linea(X(pt.x), Y(pt.y)); continue; }
      let sig = pts[(i + 1) % pts.length];
      if (!sig.on) sig = { x: (pt.x + sig.x) / 2, y: (pt.y + sig.y) / 2, on: true };
      else i++;
      d += `Q${X(pt.x)} ${Y(pt.y)} ${X(sig.x)} ${Y(sig.y)}`;
      cx = X(sig.x); cy = Y(sig.y);
    }
    d += 'z';
  }
  return d;
}

// Cada glifo se define una vez (en unidades de la fuente) y se reutiliza con <use>
const defs = new Map();
const r2 = (v) => Math.round(v * 100) / 100;
function texto(cadena, x, base, tam) {
  const escala = tam / unidadesEm;
  let d = '', cx = x;
  for (const ch of cadena) {
    const g = glifoDe(ch.codePointAt(0));
    if (g === 0 && ch !== ' ') throw new Error(`Sin glifo para "${ch}"`);
    if (ch !== ' ') {
      if (!defs.has(g)) defs.set(g, trazoGlifo(g, 0, 0, 1));
      d += `<use href="#g${g}" transform="translate(${r2(cx)} ${base}) scale(${r2(escala * 1000) / 1000})"/>`;
    }
    cx += avance(g) * escala;
  }
  return { d, ancho: cx - x };
}

// ---- Contenido: fuente de verdad del progreso (actualizar al cerrar cada fase) ----
const version = '0.4.0-beta.1';
// Mapa del proyecto: el MVP son las fases 1 a 6; la 7 y la 8 son extensiones.
const fases = [
  ['Fase 1', 'Base y acceso', 'OK'],
  ['Fase 2', 'Inventario', 'OK'],
  ['Fase 3', 'Historial', 'OK'],
  ['Fase 4', 'Vistas y PDF', 'EN CURSO'],
  ['Fase 5', 'Legal y pulido', 'PENDIENTE'],
  ['Fase 6', 'Publicación', 'PENDIENTE'],
  ['Fase 7', 'Reportes en Power BI', 'PENDIENTE'],
  ['Fase 8', 'Automatizaciones con n8n', 'PENDIENTE'],
];
const hechas = fases.filter((f) => f[2] === 'OK').length;

const AZUL = '#0018A8', GRIS = '#C0C0C0', BLANCO = '#FFFFFF', AMARILLO = '#FFFF55';
const ANCHO = 1280, ALTO = 600, MARGEN = 56;
const capas = { [GRIS]: '', [BLANCO]: '', [AMARILLO]: '', [AZUL]: '' };
const poner = (color, t) => { capas[color] += t.d; return t; };

poner(GRIS, texto(`Vitae Tech v${version}`, MARGEN, 70, 30));
poner(BLANCO, texto('Vitae Tech', MARGEN, 182, 128));
poner(AMARILLO, texto('La hoja de vida de cada equipo de cómputo', MARGEN, 232, 34));

const TAM = 30, columnas = 52;
let base = 296;
for (const [fase, nombre, estado] of fases) {
  const izquierda = `${fase}  ${nombre} `;
  const puntos = '.'.repeat(columnas - izquierda.length - estado.length - 1);
  const t = poner(GRIS, texto(izquierda + puntos + ' ', MARGEN, base, TAM));
  poner(estado === 'OK' ? BLANCO : GRIS, texto(estado, MARGEN + t.ancho, base, TAM));
  base += 33;
}

// Detalle de la fase en curso: solo lo verificado
const detalle = [
  ['Servicios por etapas', 'OK'],
  ['Cambios de componente', 'OK'],
  ['Correcciones con motivo', 'OK'],
  ['Evidencias y foto', 'OK'],
  ['Parte interna solo admin', 'OK'],
  ['Historial paginado', 'OK'],
];
const CAJA = { x: 752, y: 268, w: 472, h: 244 };
let marco = '';
for (const m of [0, 7]) marco += `<rect x="${CAJA.x + m}" y="${CAJA.y + m}" width="${CAJA.w - 2 * m}" height="${CAJA.h - 2 * m}" fill="none" stroke="${GRIS}" stroke-width="2"/>`;
const enDetalle = ` Fase ${hechas} en detalle `;
const tituloCaja = texto(enDetalle, 0, 0, 26);
const xTitulo = CAJA.x + (CAJA.w - tituloCaja.ancho) / 2;
marco += `<rect x="${n(xTitulo)}" y="${CAJA.y - 12}" width="${n(tituloCaja.ancho)}" height="26" fill="${AZUL}"/>`;
poner(BLANCO, texto(enDetalle, xTitulo, CAJA.y + 8, 26));
let baseD = CAJA.y + 58;
for (const [nombre, estado] of detalle) {
  const cols = 34;
  const izq = nombre + ' ';
  const t = poner(GRIS, texto(izq + '.'.repeat(cols - izq.length - estado.length - 1) + ' ', CAJA.x + 32, baseD, 26));
  poner(BLANCO, texto(estado, CAJA.x + 32 + t.ancho, baseD, 26));
  baseD += 33;
}

const BARRA = 52;
const pie = texto(`Fase ${hechas} de ${fases.length} completa. Backend en .NET 10 con PostgreSQL 17.`, MARGEN, ALTO - 17, 30);
capas[AZUL] += pie.d;

const titulo = `Vitae Tech v${version}. Progreso: ${fases.map((f) => `${f[0]}, ${f[1]}: ${f[2] === 'OK' ? 'completa' : f[2] === 'EN CURSO' ? 'en curso' : 'pendiente'}`).join('. ')}. Verificado en la fase ${hechas}: ${detalle.map((d) => d[0][0].toLowerCase() + d[0].slice(1)).join(', ')}.`;
const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${ANCHO}" height="${ALTO}" viewBox="0 0 ${ANCHO} ${ALTO}" role="img" aria-labelledby="titulo">
<title id="titulo">${titulo}</title>
<defs>${[...defs].map(([g, d]) => `<path id="g${g}" d="${d}"/>`).join('')}</defs>
<rect width="${ANCHO}" height="${ALTO}" rx="12" fill="${AZUL}"/>
${marco}
<g fill="${GRIS}">${capas[GRIS]}</g>
<g fill="${BLANCO}">${capas[BLANCO]}</g>
<g fill="${AMARILLO}">${capas[AMARILLO]}</g>
<path fill="${GRIS}" d="M0 ${ALTO - BARRA}H${ANCHO}V${ALTO - 12}A12 12 0 0 1 ${ANCHO - 12} ${ALTO}H12A12 12 0 0 1 0 ${ALTO - 12}Z"/>
<g fill="${AZUL}">${capas[AZUL]}</g>
</svg>
`;
fs.writeFileSync(rutaSalida, svg);
console.log(`Banner: ${rutaSalida} (${(svg.length / 1024).toFixed(1)} KB), unitsPerEm ${unidadesEm}`);
console.log(`Texto alternativo para el README (copiar en alt):
${titulo}`);
