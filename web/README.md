# Frontend de Vitae Tech

React 19 con TypeScript, Vite, Tailwind CSS 4 y React Router. Las versiones están fijadas en `package.json` (ver
[docs/decisiones.md](../docs/decisiones.md)).

## Trabajar en local

Necesitas Node.js 24 LTS (24.15 o posterior) y la API corriendo (`docker compose up --build` en la raíz). La versión de
Node está fijada en `.nvmrc` y en `engines`, y `.npmrc` activa `engine-strict`: con otra versión, `npm ci` se detiene.

```bash
npm ci
npm run dev        # http://localhost:5173
```

Vite reenvía `/api` a la API en `http://localhost:8080`, así el navegador ve un solo origen y la cookie de la sesión
viaja sin CORS. Si la API está en otro puerto, crea `web/.env.local` con `API_DESTINO=http://localhost:8093` (el archivo
no se sube). Los usuarios de prueba están en `src/VitaeTech.Api/Datos/SeedDesarrollo.cs`.

Para abrirlo desde un celular en la misma red Wi-Fi: `npm run dev:red`, que sirve por https con el certificado de
`.certs/`. La guía completa está en [docs/probar-desde-el-celular.md](../docs/probar-desde-el-celular.md).

| Comando | Qué hace |
|---|---|
| `npm run dev` | Servidor de desarrollo en `http://localhost:5173` |
| `npm run dev:red` | Lo mismo por https en la red local |
| `npm test` | Pruebas con Vitest y Testing Library (sin red: la API se simula) |
| `npm run e2e` | Punta a punta y accesibilidad con Playwright: construye la app y levanta una API y una base solo para las pruebas (puerto 8090), que borra al terminar. No toca tus datos de desarrollo. Requiere Docker y Chrome |
| `npm run lint` | oxlint; las advertencias también fallan |
| `npm run build` | Typecheck y build de producción en `dist/` |
| `npm run preview` | Sirve el build en `http://localhost:4173`, con el mismo reenvío de `/api` |

Si al abrir la app aparece "El sistema tuvo un error", revisa que la API esté al día con la rama (`docker compose up
--build`): una API anterior al bloque 1 de la Fase 4 responde 415 a la renovación de la sesión. Si está caída, la app
muestra "Sin conexión con el servidor".

## Estructura

| Carpeta | Qué hay |
|---|---|
| `src/api` | Cliente de la API: token en memoria, renovación con la cookie, errores tipados y archivos protegidos (`pedirArchivo`) |
| `src/sesion` | Estado de la sesión, rutas que piden sesión y el regreso seguro después de iniciar sesión |
| `src/arranque` | La voz del sistema (capa C): carga, sin conexión, error del sistema, espera por demasiadas peticiones y página o equipo que no existe, a pantalla completa o dentro de una página |
| `src/componentes` | Piezas de la base: campos y controles de formulario, botones, avisos, marcos de las páginas, el recorrido de un servicio, la línea de vida con las acciones de cada servicio, la parte interna del técnico, los estados vacíos y las imágenes que llegan con el token |
| `src/paginas` | Iniciar sesión, crear la contraseña de una invitación, el panel del técnico, la lista de equipos (y "Por revisar") y la ficha del equipo (`/equipos/:codigo`, la ruta del QR) |
| `src/paginas/acciones` | Una página por acción: alta del equipo, confirmar (y ajustar y confirmar), rechazar, dar de baja, abrir servicio, registrar la etapa siguiente, evidencia, foto, parte interna y las correcciones (`Correcciones.tsx`). Las del técnico no existen para el cliente |
| `src/paginas/administracion` | Solo el técnico: empresas, usuarios (solo crea clientes), sus empresas y el enlace de invitación, que nunca se guarda |
| `src/utilidades` | Consultas a la API, formularios (`useFormulario`, `usePasos`) con borrador en la pestaña (`borrador.ts`), archivos con URL `blob:`, la comparación palabra por palabra de las correcciones (`diferencias.ts`) y formatos iguales a los del PDF |
| `e2e` | Un servicio completo, el alta del cliente, la recarga durante una renovación y la revisión AA (propia y con axe-core). Entre dos ejecuciones hay que esperar un minuto, por el límite de inicios de sesión |
| `src/tema` | Tema oscuro (el de siempre) y claro |
| `src/estilos.css` | Paleta, tokens por tema y fuentes |
| `public/fuentes` | Fuentes autoalojadas en woff2 con sus licencias |

## Fuentes

Las tres tienen licencia SIL Open Font License 1.1 (el texto está junto a cada una) y se sirven desde aquí, sin pedir
nada a servicios de terceros. Están recortadas al latín (rango Latin1 de IBM Plex), que cubre el español completo.

| Archivo | Familia | Origen | Cambios |
|---|---|---|---|
| `InstrumentSans-Latin.woff2` | Instrument Sans, peso variable de 400 a 700 | `fonts/variable/InstrumentSans[wdth,wght].ttf` de github.com/Instrument/instrument-sans | Ancho fijado en 100 y recorte al latín con fonttools |
| `VT323-Latin.woff2` | VT323 | `ofl/vt323/VT323-Regular.ttf` de github.com/google/fonts | Recorte al latín con fonttools |
| `IBMPlexMono-Medium-Latin1.woff2` | IBM Plex Mono Medium | `packages/plex-mono/fonts/split/woff2` de github.com/IBM/plex | Ninguno: es el recorte que publica IBM. "Plex" es un nombre reservado de la licencia y una versión modificada no podría llevarlo |
