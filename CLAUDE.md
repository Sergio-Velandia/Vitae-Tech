# CLAUDE.md: Vitae Tech

Hoja de vida digital de los equipos de cómputo que atiende un técnico independiente. Proyecto de grado.
Backend en .NET 10; el frontend (React + TypeScript, ver diagrama C4) llega en fases posteriores.

## Reglas de trabajo

- Se sigue el PLAYBOOK del dueño: `PLAYBOOK.md`, en su carpeta `Skills-MdS`, fuera del repo (fases, plan antes de código,
  commits en español, SemVer, push y tags solo con OK, no añadir dependencias sin preguntar).
- Contexto de los demás proyectos: `ECOSISTEMA.md` en la misma carpeta.
- Si una regla del PLAYBOOK choca con este archivo, gana este archivo, pero hay que avisarlo.
- Decisiones importantes, con fecha y porqué: [docs/decisiones.md](docs/decisiones.md).
- Datos de ejemplo siempre ficticios. Nada de datos personales reales en el repo ni en el historial.

## Fases (8 en total; el MVP son las fases 1 a 6)

| Fase | Qué | Estado |
|---|---|---|
| 1 | Base y acceso: autenticación, roles y aislamiento entre empresas (solo backend) | hecha, `v0.1.0` |
| 2 | Inventario: ficha técnica, alta revisada por el admin, eventos, invitaciones, límite de intentos, paginación y etiqueta de activo con QR | hecha, `v0.2.0` |
| 3 | Historial: servicios por etapas, cambios de componente, correcciones, evidencias, foto y parte interna | hecha, `v0.3.0` |
| 4 | Vistas y PDF | en curso |
| 5 | Legal y pulido (Ley 1581) y traslado de equipos entre empresas | pendiente |
| 6 | Publicación | pendiente |
| 7–8 | Reportes en Power BI y automatizaciones con n8n (extensiones, fuera del MVP) | pendientes |

## Stack

.NET 10 (LTS) · ASP.NET Core Web API con controladores · EF Core 10 + Npgsql · PostgreSQL 17 ·
JWT con refresh token rotativo · Swashbuckle · xUnit v3 + WebApplicationFactory + Testcontainers ·
Docker Compose · GitHub Actions.

Frontend en `web/`: React 19 + TypeScript 7 · Vite 8 · Tailwind CSS 4 · React Router 8 · lucide-react · Vitest +
Testing Library + jsdom · oxlint · Playwright (capturas y punta a punta). Versiones fijadas sin `^` en
`web/package.json`, cuya `version` sigue a la del proyecto. Node 24 LTS fijado en `web/.nvmrc` y `engines`
(`^24.15.0`), con `engine-strict` en `web/.npmrc`.

Versiones de paquetes centralizadas en `Directory.Packages.props`. La versión del proyecto vive en
`Directory.Build.props` (`<Version>`) y se sincroniza con `CHANGELOG.md`, el tag y el banner del README. El banner es la fuente de verdad del progreso: al
cambiar la versión o el estado de una fase se edita `docs/banner/generar.js`, se ejecuta `node docs/banner/generar.js`
y se copia en el `alt` del README el texto que imprime. También se actualiza el encabezado de Swagger
(`Documentacion/ConfiguracionSwagger.cs`, "Fase N de 8"), que `DocumentacionTests` comprueba.

## Mapa del código

Un solo proyecto de API, una carpeta por componente del diagrama C4:

| Carpeta | Componente C4 | Qué hay |
|---|---|---|
| `src/VitaeTech.Api/Dominio` | — | Entidades del ER: Empresa, Usuario, Membresia, Equipo, FichaTecnica, Evento (TPH), EtapaServicio, Correccion, EventoInterno, Evidencia, Adjunto y enums |
| `src/VitaeTech.Api/Datos` | Acceso a datos | DbContext, configuraciones EF, migraciones (con los triggers que protegen el historial), paginación, seed de desarrollo |
| `src/VitaeTech.Api/Acceso` | Política de acceso por empresa | `IContextoUsuario` y alcances (Ninguno, Empresas, Total) |
| `src/VitaeTech.Api/Autenticacion` | Autenticación | Login, refresh rotativo en la cookie HttpOnly `vitae_sesion` (`CookieSesion`), logout, /me, emisión y validación de JWT, límite de intentos |
| `src/VitaeTech.Api/Empresas`, `Usuarios` | Empresas y usuarios | CRUD admin de empresas, usuarios y membresías; invitaciones de un solo uso |
| `src/VitaeTech.Api/Inventario` | Inventario | Alta, confirmación, rechazo y baja de equipos, `DatosEquipo` (instantáneas de identificación y ficha) y etiqueta de activo en SVG |
| `src/VitaeTech.Api/Historial` | Historial | Servicios por etapas, cambios de componente, correcciones, historial paginado (`LectorHistorial`) y parte interna |
| `src/VitaeTech.Api/Adjuntos` | Historial | Evidencias y foto: `NormalizadorArchivos` (SkiaSharp), `IAlmacenAdjuntos` (PostgreSQL) y descargas |
| `src/VitaeTech.Api/Informes` | Informes (servicio de PDF) | PDF del historial y de la orden de servicio con SkiaSharp: `MaquetaPdf` (líneas y páginas), `PapelPdf` (hoja, tintas y fuentes TTF incrustadas) y `TextosPdf` (fechas en hora de Colombia) |
| `src/VitaeTech.Api/Validacion` | — | `SinSecretos`: rechaza claves de licencia y contraseñas en textos libres |
| `src/VitaeTech.Api/OpcionesApp.cs` | — | `App:UrlFrontend` y su validación al arrancar |
| `src/VitaeTech.Api/OpcionesTecnico.cs` | — | `App:Tecnico:*`: datos del técnico que encabezan la orden de servicio, validados al arrancar |
| `src/VitaeTech.Api/PoliticaCors.cs` | — | CORS: solo el origen de `App:UrlFrontend`, con credenciales |
| `src/VitaeTech.Api/Documentacion` | — | Configuración de Swagger |
| `tests/VitaeTech.Api.Tests` | — | Pruebas de integración con PostgreSQL real |
| `scripts/certificado-local.mjs`, `docker-compose.red-local.yml` | — | https en la red local para probar desde un celular (`docs/probar-desde-el-celular.md`) |
| `docs/banner`, `docs/etiqueta` | — | Generadores en Node del banner y de los textos en trazos de la etiqueta (`TrazosEtiqueta.cs`) |
| `web/src/api`, `web/src/sesion` | SPA | Cliente de la API (token en memoria, renovación única, `pedirArchivo` para archivos protegidos), estado de la sesión, rutas que piden sesión y `?volver=` seguro |
| `web/src/arranque` | SPA | Capa C: recuadro de arranque y pantallas del sistema (carga, sin conexión, error, 404, vacío) |
| `web/src/componentes`, `paginas`, `tema` | SPA | Base: campos y controles, botones, avisos, marcos, línea de vida (con las acciones de cada servicio y la parte interna del admin) e imágenes con token; páginas (lista, "Por revisar" y ficha en `/equipos/:codigo`, la ruta del QR); tema oscuro y claro |
| `web/src/paginas/acciones` | SPA | Una página por acción bajo `/equipos/:codigo/…` (alta en `/equipos/nuevo`): confirmar (y ajustar y confirmar), rechazar, baja, abrir servicio, etapa siguiente, evidencia, foto, parte interna y correcciones (`Correcciones.tsx`: datos del equipo, etapa y cambio). Las del admin no existen para el cliente |
| `web/src/paginas/administracion` | SPA | Solo admin, bajo `/administracion`: empresas, usuarios (la app solo crea clientes), membresías y enlace de invitación (solo en memoria, nunca guardado) |
| `web/src/utilidades` | SPA | `useConsulta`, `useServicioAbierto`, `useArchivo` (URL `blob:` que se liberan), `useFormulario` con borrador por persona en `sessionStorage` (`borrador.ts`, se borra al cerrar sesión), `usePasos`, `diferencias.ts` (comparación palabra por palabra de las correcciones) y formatos iguales a los del PDF (hora de Colombia) |
| `web/src/estilos.css`, `web/public/fuentes` | SPA | Paleta y tokens por tema; fuentes woff2 autoalojadas con sus licencias |
| `web/src/diseno.test.ts` | — | Reglas de diseño con prueba: sin colores sueltos, capa C solo en `arranque`, sin rojo, movimiento reducido |

## Reglas técnicas que no se rompen

- **El aislamiento por empresa vive solo en los filtros globales de `VitaeDbContext`.** Ningún controlador filtra
  por empresa a mano. El admin ve todo porque `ContextoUsuarioHttp` le da alcance `Total` de forma explícita; sin
  usuario o con rol desconocido el alcance es `Ninguno` (no se ve nada).
- Un recurso de otra empresa responde **404**, nunca 403: no se revela que existe.
- Login: mismo 401 y mismo mensaje para correo inexistente, clave incorrecta y usuario inactivo.
- Base de datos en snake_case; enums guardados como texto (`"persona_natural"`, `"de_baja"`) con CHECK.
- Secretos solo por variables de entorno o user-secrets (`Jwt__Clave`, `ConnectionStrings__Postgres`).
  Las credenciales de prueba viven solo en `Datos/SeedDesarrollo.cs`, nunca en el README.
- Toda regla de acceso nueva lleva su prueba que falle si se rompe (ver `AislamientoTests`).
- **La parte interna (notas, precio, minutos) solo la ve el admin**, por el filtro global de `EventoInterno`. Toda ruta
  nueva se agrega a `RecorridoDeRutasTests`, que falla si alguna no tiene llamada o si un cliente ve un centinela.
- **Lo registrado no se edita ni se borra**: los triggers de PostgreSQL lo impiden. Un error se arregla con una
  corrección con motivo, que guarda la versión anterior y la nueva. "Asignado a" nunca va en las versiones (Ley 1581).
- Los archivos se validan por sus primeros bytes y las imágenes se vuelven a codificar sin metadatos. Las descargas
  llevan `nosniff`, CSP `default-src 'none'; sandbox` y `no-store`.
- Advertencias = errores; `dotnet format --verify-no-changes` debe pasar. En `web/`, `npm run lint` falla con
  advertencias y `npm run build` incluye el typecheck.
- **Frontend: el token de acceso solo en memoria y nunca dos renovaciones a la vez.** La API revoca todas las sesiones
  si recibe dos veces el mismo refresh: toda petición con sesión pasa por `pedir` o `renovarSesion` de
  `web/src/api/cliente.ts`, que comparten la renovación en curso y se turnan entre pestañas con Web Locks.
- **Frontend: los archivos protegidos (foto, evidencias, etiqueta, PDF) nunca se abren con su URL.** Se piden con
  `pedirArchivo` y se muestran con URL `blob:`. La ficha nunca llama a rutas `/interno` ni pinta campos que no conoce
  (prueba con centinelas en `FichaEquipo.test.tsx`).

## Comandos

```bash
dotnet build VitaeTech.slnx
dotnet test --solution VitaeTech.slnx          # requiere Docker corriendo (Testcontainers)
dotnet format VitaeTech.slnx --verify-no-changes
dotnet ef migrations add <Nombre> -p src/VitaeTech.Api -o Datos/Migraciones
docker compose up --build                       # requiere .env (copiar .env.example)
node scripts/certificado-local.mjs              # certificado https para probar desde el celular
docker compose -f docker-compose.yml -f docker-compose.red-local.yml up --build -d
cd web && npm ci                                # frontend (Node 24 LTS)
npm run dev                                     # http://localhost:5173, reenvía /api a localhost:8080
npm run dev:red                                 # https en la red local con el certificado de .certs/
npm test && npm run lint && npm run build       # pruebas (API simulada), lint y build con typecheck
```

## Diseño

Todo lo que se vea de Vitae Tech (frontend de las fases siguientes, README, Swagger) sigue las guías de la carpeta
`Skills-MdS` del dueño, fuera del repo:

- `guia-maestra-diseno-web.md`: identidad visual, reglas de interfaz, UX copy, sistema de diseño, accesibilidad,
  crítica y checklist de entrega.
- `guia-animacion-web.md`: movimiento.
- `ECOSISTEMA.md`: identidad compartida con los demás proyectos.

### Identidad: una base y tres dueños

La app tiene una base sobria. Encima, tres conceptos salidos del oficio; **cada uno es dueño de un momento del
producto y nunca se mezclan en la misma pantalla ni en el mismo documento.** La base va en todas partes.

| Capa | Es dueña de | Nunca aparece en |
|---|---|---|
| **Base** | Todas las pantallas, tema oscuro (por defecto) y claro. Fondo gris neutro, Instrument Sans, acento azul. | Sellos, papel con copias, VT323, rojo, iconos médicos. |
| **C. Arranque** (la voz del sistema) | Banner del README, pantalla de carga, estados vacíos, errores del sistema (500, sin conexión). Recuadro azul BIOS con VT323. | Fichas, formularios, tablas, errores de validación, documentos impresos. |
| **B. Orden de servicio** (lo que se imprime y se firma) | Orden de servicio al recibir un equipo, PDF del historial para el cliente, sellos EN REVISIÓN y ENTREGADO, número consecutivo en rojo. Tres copias (cliente, técnico, archivo) en papel blanco, cada una con su franja de color. | Pantallas de la app. El papel con copias y los sellos solo existen en esos documentos. |
| **A. Historia clínica** (el vocabulario) | Nombres de las etapas de un servicio: Ingreso, Diagnóstico, Tratamiento, Entrega. Etiqueta de activo plateada con QR, código VT y serial. | Electrocardiogramas, monitores de pulso, cruces o iconos de hospital. |

- A es vocabulario: sus palabras pueden aparecer donde haga falta (por ejemplo "Etapa: Ingreso" en una orden), pero
  su único elemento visual es la etiqueta de activo.
- **Dos niveles que no se mezclan.** La *línea de vida del equipo* lista todos sus eventos en el tiempo, como en el
  ER: alta (registro del equipo), servicios, cambios de componente, traslados, correcciones y baja. Las *etapas de un
  servicio* (Ingreso, Diagnóstico, Tratamiento, Entrega) viven dentro de cada evento de tipo servicio. En la ficha, la
  línea de vida lista los eventos y solo el servicio en curso despliega sus etapas.
- La última etapa se llama **Entrega**, no "Alta": "alta" ya es el evento que registra el equipo. El botón que cierra
  un servicio dice "Registrar entrega".
- Los sellos usan el mismo azul y se distinguen por texto y borde: **EN REVISIÓN** con borde simple (etapas Ingreso,
  Diagnóstico y Tratamiento), **ENTREGADO** con borde doble (etapa Entrega).
- Nada de logos ni nombres de fabricantes reales de BIOS: la pantalla de arranque solo dice "Vitae Tech".

**Qué se aplica en cada fase.** Fase 1: solo C (banner del README con los checks como fuente de verdad del progreso,
insignias y tema de Swagger). Fase 2: la etiqueta de activo de A. Fase 3: solo el vocabulario de A (nombres de las etapas en la API). A y B se aplican en las fases que construyan sus piezas (ficha, etiqueta y línea de
vida; orden de servicio e informes PDF).

### Paleta (tokens)

Un solo azul para la BIOS, la tinta de sello y el acento del tema claro. Contrastes medidos con la fórmula WCAG.

| Token | Valor | Uso | Contraste medido |
|---|---|---|---|
| `--azul-vitae` | `#0018A8` | Fondo BIOS, tinta de sello, acento del tema claro | Blanco encima 12,38:1; `#C0C0C0` encima 6,81:1; sobre `#F6F6F4` 11,44:1; sobre copia rosada 9,51:1 |
| `--azul-vitae-oscuro` | `#8596FF` | Acento del tema oscuro (el azul base no pasa: 1,35:1) | Sobre `#1B1E22` 6,22:1; `#141619` encima 6,74:1 |
| `--rojo-consecutivo` | `#B3261E` | Solo el N.º de la orden, solo en papel | Sobre copia rosada 5,02:1 (peor caso) |
| `--bios-texto` / `--bios-resaltado` | `#C0C0C0` / `#FFFF55` | Texto y foco dentro de la BIOS | `#FFFF55` con el azul 11,61:1 |
| Neutros oscuros | `#141619` fondo, `#1B1E22` panel, `#ECEEF0` texto, `#A3A9B1` secundario, `#6B727B` borde de control | Base oscura | Texto 15,58:1; secundario 7,06:1; borde 3,44:1 |
| Neutros claros | `#F6F6F4` fondo, `#FFFFFF` panel, `#1A1C1F` texto, `#5B616A` secundario, `#767C84` borde de control | Base clara | Texto 17,08:1; secundario 5,77:1; borde 3,89:1 |
| Papel | `#FFFFFF`; tinta `#1A1C1F`, secundaria `#4A4F57`; franjas de copia: cliente `#0018A8`, técnico `#8F6A00`, archivo `#A3346B` | Solo documentos de B | Tinta 17,08:1 y secundaria 8,24:1 sobre blanco; franjas 12,38:1, 4,97:1 y 6,44:1 |
| Plata | `#E8ECF0`, `#C9D0D8`, `#AEB6C0`, `#D9DEE4`; texto `#1B2129` | Solo la etiqueta de activo | Texto 7,91:1 en la zona más oscura |

- El rojo no se usa para errores ni alertas. Los errores de validación van con icono, texto y borde en los colores de
  la base, ligados al campo con `aria-describedby` y anunciados con `aria-live`; los del sistema, en el recuadro de C.
- Lejos de los acentos de los otros proyectos: Moss (verde musgo), Nexus (coral), Taste (violeta), portafolio
  (dorado y grafito). Colores siempre como tokens, nunca hex sueltos en componentes.

### Tipografía

Máximo tres familias, todas con licencia OFL y **autoalojadas** (woff2 dentro del proyecto, nada de Google Fonts):

- **Instrument Sans:** toda la interfaz y los textos impresos de la orden. Base de 16 px, líneas de menos de ~80
  caracteres.
- **VT323:** solo en los momentos de C. Nunca en textos largos ni formularios.
- **IBM Plex Mono:** seriales, QR, códigos VT y campos llenos de la boleta.

La guía maestra pide una o dos familias; tres es una decisión explícita del dueño (ver `docs/decisiones.md`).

### Reglas generales

- **Paleta y temas:** tema oscuro por defecto, tema claro disponible; ambos verificados.
- **Animaciones:** solo `transform` y `opacity`, nunca `transition: all`, un único momento protagonista por pantalla,
  `prefers-reduced-motion` respetado animación por animación.
- **Accesibilidad:** WCAG 2.1 AA verificada (contraste ≥ 4,5:1 en texto, ≥ 3:1 en componentes), foco visible,
  todo usable con teclado, áreas táctiles ≥ 44 px, alternativa textual para gráficos y diagramas.
- **Evitar las señales de plantilla** de la sección 4.3 de la guía (eyebrows en mayúsculas, listas "A · B · C",
  flechas "→" decorativas, hover que eleva cada tarjeta, emojis como iconos, degradados morados).
- Verificar con capturas reales a 375, 768, 1024 y 1440 px antes de dar algo por terminado.
- Interfaz en español; textos según la sección 7 de la guía (CTAs con verbo, errores con qué pasó y cómo arreglarlo).

## Dónde quedamos

Fase 3 publicada: `v0.3.0` en `main`, con su release en GitHub (215 pruebas, CI en verde). Fase 4 (Vistas y PDF) en
curso en la rama `feat/fase-4-vistas-y-pdf`, con el plan aprobado en [docs/decisiones.md](docs/decisiones.md):

1. API para el frontend: refresh en cookie HttpOnly, logout, CORS y https en la red local para probar desde el
   celular. **Hecho**, y probado por el dueño en su celular en el bloque 4.
2. PDF en la API (historial y orden de servicio), con PdfPig en las pruebas, y la orden con los datos del técnico
   (`App__Tecnico__*`) y el nombre del cliente. **Hecho**: 243 pruebas, CI en verde en la rama.
3. Base del frontend en `web/`: Vite, tokens, temas, fuentes, router, cliente de la API, pantallas de C, login e
   invitación, trabajo de Node en la CI. **Hecho y revisado por el dueño**: 73 pruebas del frontend, CI en verde en la
   rama, Node 24 LTS fijado, recuadro de arranque como panel compacto centrado (opción A).
4. Consulta: listado, ficha, línea de vida, ruta del QR, evidencias y foto, botón del PDF. **Hecho y revisado por el
   dueño**: búsqueda por código en la API (`?buscar=`), 248 pruebas de .NET y 113 del frontend, CI en verde.
   **Criterio de salida 1 cumplido** (2026-12-20): el dueño escaneó el QR de VT-TREB0001 con su celular (Motorola,
   Chrome), la app pidió iniciar sesión con el mensaje del equipo, entró como Laura y vio la ficha, la línea de vida y
   el PDF sin errores; como Andrés Rojas, "Equipo no encontrado". Ya quitó la autoridad del celular y la regla del
   firewall.
5. Trabajo del técnico, con el plan aprobado en [docs/decisiones.md](docs/decisiones.md): cola de revisión, alta del
   equipo por el técnico y por el cliente (RF-07), servicio por etapas desde la ficha, evidencias y foto, parte
   interna solo para el admin, imprimir la orden, baja y borrador de los formularios en la pestaña. **Hecho**: 251
   pruebas de .NET (incluidos los mensajes de validación en español, que no estaban en el plan) y 147 del frontend,
   7 sabotajes atrapados y un recorrido de punta a punta contra la API real (alta de Laura, revisión, servicio
   completo, evidencia, foto, parte interna, orden y baja; Laura no pidió `/interno` ni una vez). Publicado como
   `v0.4.0-beta.1`.
5b. Correcciones y administración de empresas, usuarios e invitaciones, con el plan aprobado en
   [docs/decisiones.md](docs/decisiones.md). **Hecho, falta la revisión del dueño**: correcciones con motivo (datos del
   equipo, etapa y cambio) con lo que cambió resaltado palabra por palabra, "Ajustar los datos y confirmar", y
   administración (la app solo crea clientes; contraseñas siempre por enlace de invitación). 183 pruebas del frontend,
   12 sabotajes atrapados y un recorrido contra la API real. Sin cambios en la API.
5c. **Requisitos del mapa que faltan, antes del bloque 6** (verificados en el código el 2026-12-21; todavía sin plan
   ni código):
   - RF-15: fecha del último servicio en el listado de equipos. Falta del todo: `EquipoDto` no la trae y la lista no
     la muestra.
   - RF-16: buscar por serial, nombre o usuario asignado (este último solo el admin), no solo por código. Falta:
     `GET /api/equipos?buscar=` solo filtra por `CodigoQr`. Hay que definir qué es "nombre" (marca y modelo, o la
     empresa); "asignado a" no sale nunca en versiones ni documentos (Ley 1581), así que buscar por él es solo del admin.
   - RF-18: panel del técnico con los pendientes de revisión y los equipos sin servicio en más de seis meses. A medias:
     existe la cola "Por revisar" (`/revision`), pero no hay panel ni consulta de equipos sin servicio reciente.
6. Cierre: capturas, accesibilidad, crítica, criterio de salida de punta a punta, documentación y 0.4.0. Incluye
   tres ajustes del login que pidió el dueño al revisarlo:
   - quitar los "…" del texto de ejemplo del correo (`nombre@empresa.com`);
   - "Cerrar sesión" más discreto en el celular;
   - un elemento de identidad a la derecha del formulario en escritorio, donde hoy queda espacio vacío.

   Y cinco de la consulta, que pidió el dueño al revisar el bloque 4 (para la crítica):
   - el estado del equipo en la lista como etiqueta visual (borde, icono y texto, sin rojo), para distinguir de un
     vistazo Activo, Pendiente y De baja;
   - agregar la foto no se llama "Corrección": título propio ("Foto agregada"), en la app y en el PDF; "Corrección"
     queda para errores reales;
   - en las correcciones de texto, resaltar solo la parte que cambió entre "Antes" y "Ahora" (hecho en el bloque 5b, a
     pedido del dueño);
   - "Lo registró el técnico" solo cuando no sea lo normal (por ejemplo, si lo registró el cliente), sin repetirlo en
     cada evento;
   - limitar la altura de la vista previa de las evidencias.

   Y uno de la sesión, que pidió el dueño al aprobar el bloque 5:
   - al cerrar sesión de forma explícita, el inicio de sesión no ofrece volver a la página anterior (se limpia el
     destino guardado). Si la sesión vence o se entra por el QR, el regreso se mantiene.

**Siguiente paso: la revisión del bloque 5b por el dueño** (capturas antes del push) y después el plan del 5c
(RF-15, RF-16 y RF-18), antes del bloque 6. El dueño aprobó el bloque 5 el 2026-12-20.

Los pendientes que ya están anotados en [docs/decisiones.md](docs/decisiones.md):

- Fase 5: traslado de equipos entre empresas, y borrado de datos personales (RF-21) anonimizando al usuario sin tocar
  eventos.
- Fase 6: `ForwardedHeaders` detrás de un proxy para que el límite de intentos vea la IP real, y qué hacer con Swagger
  en producción (`swagger.json` nombra los campos internos).
