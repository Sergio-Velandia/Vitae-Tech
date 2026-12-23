/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Dirección de la API cuando no está en el mismo origen (Fase 6). Vacía en desarrollo: Vite reenvía /api. */
  readonly VITE_API_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
