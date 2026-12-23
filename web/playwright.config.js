// Pruebas de punta a punta: la app compilada contra la API y la base de datos reales, en Chrome.
//
//   docker compose up --build -d     la API con los datos ficticios (desde la raíz)
//   npm run e2e                      compila la app, la sirve y corre las pruebas de e2e/
//
// Con API_DESTINO se prueba contra otra API. Las pruebas crean sus propios equipos: se pueden repetir.
import { defineConfig } from '@playwright/test'

const puerto = 4174

export default defineConfig({
  testDir: './e2e',
  testMatch: '*.e2e.js',
  outputDir: './node_modules/.e2e',
  // La API limita los inicios de sesión: cada archivo entra una vez por persona, y nada se repite solo.
  retries: 0,
  timeout: 120_000,
  expect: { timeout: 10_000 },
  reporter: process.env.CI ? [['list'], ['github']] : 'list',
  use: {
    baseURL: `http://localhost:${puerto}`,
    channel: 'chrome',
    locale: 'es-CO',
    screenshot: 'only-on-failure',
    trace: 'retain-on-failure',
  },
  webServer: {
    command: `npm run build && npx vite preview --port ${puerto}`,
    url: `http://localhost:${puerto}`,
    timeout: 60_000,
    reuseExistingServer: false,
  },
})
