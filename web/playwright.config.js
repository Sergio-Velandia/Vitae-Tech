// Pruebas de punta a punta: la app compilada contra la API y la base de datos reales, en Chrome.
//
//   npm run e2e     levanta una API y una base solo para las pruebas, compila la app, las corre y borra todo
//
// Lo hace scripts/e2e.mjs, que también dice contra qué API se prueba (API_DESTINO).
import { defineConfig } from '@playwright/test'

const puerto = 4174

// Sin esto, `npx playwright test` a secas escribiría en la base de desarrollo.
if (!process.env.API_DESTINO) throw new Error('Usa `npm run e2e`: levanta la API y la base propias de las pruebas.')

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
