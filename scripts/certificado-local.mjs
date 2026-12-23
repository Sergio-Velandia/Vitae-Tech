// Genera el certificado https de desarrollo para probar Vitae Tech desde un celular en la red local.
// Usa mkcert (https://github.com/FiloSottile/mkcert): crea una autoridad local y un certificado firmado por ella para
// localhost y la IP de este equipo. El certificado queda en .certs/ (ignorado por git) y lo usan la API (con
// docker-compose.red-local.yml) y, desde el bloque 3 de la Fase 4, el servidor de Vite.
//
//   node scripts/certificado-local.mjs              detecta la IP de la red local
//   node scripts/certificado-local.mjs 192.168.1.50  usa esa IP
//
// Si mkcert no está en el PATH, indica su ruta con la variable MKCERT.
// Guía completa: docs/probar-desde-el-celular.md
'use strict';
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const raiz = path.resolve(import.meta.dirname, '..');
const carpeta = path.join(raiz, '.certs');
const certificado = path.join(carpeta, 'vitae-local.pem');
const llave = path.join(carpeta, 'vitae-local-key.pem');
const mkcert = process.env.MKCERT || 'mkcert';

// Interfaces virtuales que no ve el celular: WSL, Docker, máquinas virtuales.
const virtual = /vethernet|wsl|docker|virtualbox|vmware|hyper-v|^veth|^br-|^lo/i;
const esIpv4 = (ip) => /^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})$/.test(ip) && ip.split('.').every((n) => Number(n) <= 255);

function ipsDeLaRed() {
  return Object.entries(os.networkInterfaces())
    .filter(([nombre]) => !virtual.test(nombre))
    .flatMap(([, direcciones]) => direcciones ?? [])
    .filter((d) => d.family === 'IPv4' && !d.internal && !d.address.startsWith('169.254.'))
    .map((d) => d.address);
}

const pedidas = process.argv.slice(2);
const ips = pedidas.length > 0 ? pedidas : ipsDeLaRed();
if (ips.length === 0) {
  console.error('No encontré una IP de red local. Pásala como argumento: node scripts/certificado-local.mjs 192.168.1.50');
  process.exit(1);
}
const malas = ips.filter((ip) => !esIpv4(ip));
if (malas.length > 0) {
  console.error(`No son direcciones IPv4: ${malas.join(', ')}`);
  process.exit(1);
}

let caroot;
try {
  caroot = execFileSync(mkcert, ['-CAROOT'], { encoding: 'utf8' }).trim();
} catch {
  console.error('No encontré mkcert. Instálalo (Windows: winget install FiloSottile.mkcert; macOS: brew install mkcert;'
    + ' Linux: ver https://github.com/FiloSottile/mkcert) o indica su ruta con la variable MKCERT.');
  process.exit(1);
}

fs.mkdirSync(carpeta, { recursive: true });
execFileSync(mkcert, ['-cert-file', certificado, '-key-file', llave, 'localhost', '127.0.0.1', '::1', ...ips], { stdio: 'inherit' });

const ip = ips[0];
console.log(`
Certificado listo en .certs/ para localhost y ${ips.join(', ')}.

Agrega a tu .env (ver .env.example):
  IP_RED_LOCAL=${ip}
  APP_URL_FRONTEND=https://${ip}:5173

Para que el celular confíe en el certificado, instala en él la autoridad local:
  ${path.join(caroot, 'rootCA.pem')}
Copia SOLO rootCA.pem. Nunca compartas rootCA-key.pem: con ella se firma cualquier certificado.

Siguiente paso: docs/probar-desde-el-celular.md`);
