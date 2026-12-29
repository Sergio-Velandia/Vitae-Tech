// Configuración de Vite y de Vitest para el frontend de Vitae Tech.
//
//   npm run dev       http://localhost:5173, para trabajar en este computador.
//   npm run dev:red   https en todas las interfaces, para probar desde un celular en la red local con el certificado de
//                     mkcert (node scripts/certificado-local.mjs). Guía: docs/probar-desde-el-celular.md.
//   npm run demo      la demo pública en http://localhost:5180, con su propia API y su propia base (scripts/demo.mjs).
//
// En todos los modos, Vite reenvía /api a la API (http://localhost:8080, o API_DESTINO en web/.env.local). Así el
// navegador ve un solo origen y la cookie de la sesión, limitada a /api/auth, viaja sin CORS.
import fs from 'node:fs'
import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig, loadEnv } from 'vite'

const raizRepositorio = path.resolve(import.meta.dirname, '..')

function certificadoLocal() {
  const carpeta = path.join(raizRepositorio, '.certs')
  const cert = path.join(carpeta, 'vitae-local.pem')
  const key = path.join(carpeta, 'vitae-local-key.pem')
  if (!fs.existsSync(cert) || !fs.existsSync(key)) {
    throw new Error('Falta el certificado de desarrollo en .certs/. Créalo con: node scripts/certificado-local.mjs '
      + '(guía en docs/probar-desde-el-celular.md).')
  }
  return { cert: fs.readFileSync(cert), key: fs.readFileSync(key) }
}

export default defineConfig(({ mode }) => {
  // Sin prefijo VITE_: el destino del reenvío es configuración del servidor de desarrollo y no llega al navegador.
  const { API_DESTINO = 'http://localhost:8080' } = loadEnv(mode, import.meta.dirname, 'API_')
  const enRed = mode === 'red'
  const reenvio = { '/api': { target: API_DESTINO, changeOrigin: true } }

  return {
    plugins: [react(), tailwindcss()],
    server: {
      port: 5173,
      strictPort: true,
      host: enRed ? true : 'localhost',
      https: enRed ? certificadoLocal() : undefined,
      proxy: reenvio,
    },
    preview: { port: 4173, strictPort: true, proxy: reenvio },
    build: { target: 'es2023', sourcemap: true },
    test: {
      environment: 'jsdom',
      setupFiles: ['./src/pruebas/configuracion.ts'],
      restoreMocks: true,
      // Un tope para lo que se cuelga, no una medida de velocidad: con el computador ocupado, una prueba larga tarda mucho más.
      // Una que se pasa del tope sigue corriendo de fondo y daña a la siguiente.
      testTimeout: 60_000,
      unstubGlobals: true,
      // Sin esto Vitest entrega vacío el CSS, y src/diseno.test.ts necesita leer estilos.css tal cual (?raw).
      css: { include: [/estilos\.css/] },
    },
  }
})
