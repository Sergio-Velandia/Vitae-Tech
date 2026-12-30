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
| 4 | Vistas y PDF: app para los dos roles, panel, correcciones, administración, PDF del historial y orden de servicio | hecha, `v0.4.0` |
| 5 | Legal y pulido (Ley 1581) y traslado de equipos entre empresas, borrado de datos y demo | hecha, `v0.5.0`, sin publicar |
| 6 | Publicación | pendiente |
| 7–8 | Reportes en Power BI y automatizaciones con n8n (extensiones, fuera del MVP) | pendientes |

## Stack

.NET 10 (LTS) · ASP.NET Core Web API con controladores · EF Core 10 + Npgsql · PostgreSQL 17 ·
JWT con refresh token rotativo · Swashbuckle · xUnit v3 + WebApplicationFactory + Testcontainers ·
Docker Compose · GitHub Actions.

Frontend en `web/`: React 19 + TypeScript 7 · Vite 8 · Tailwind CSS 4 · React Router 8 · lucide-react · Vitest +
Testing Library + jsdom · oxlint · Playwright (capturas y punta a punta) · axe-core (solo desarrollo). Versiones fijadas sin `^` en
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
| `src/VitaeTech.Api/Dominio` | — | Entidades del ER: Empresa, Usuario, Membresia, Equipo, FichaTecnica, Evento (TPH), EtapaServicio, Correccion, Traslado y TrasladoReservado, EventoInterno, Evidencia, Adjunto, ResumenServicio (vista `servicio_resumen`) y enums |
| `src/VitaeTech.Api/Datos` | Acceso a datos | DbContext, configuraciones EF, migraciones (con los triggers que protegen el historial), paginación, seed de desarrollo |
| `src/VitaeTech.Api/Acceso` | Política de acceso por empresa | `IContextoUsuario` y alcances (Ninguno, Empresas, Total) |
| `src/VitaeTech.Api/Autenticacion` | Autenticación | Login, refresh rotativo en la cookie HttpOnly `vitae_sesion` (`CookieSesion`), logout, /me, emisión y validación de JWT, límite de intentos y de altas (`LimiteIntentos.cs`, con `LimitadorVentana`, que dice cuánto falta de verdad) |
| `src/VitaeTech.Api/Empresas`, `Usuarios` | Empresas y usuarios | CRUD admin de empresas, usuarios y membresías; invitaciones de un solo uso; `PoliticaContrasena` (qué contraseñas se rechazan y por qué), igual a `web/src/contrasenas/politica.ts` y probadas con `tests/casos-contrasena.json` |
| `src/VitaeTech.Api/Inventario` | Inventario | Alta, confirmación, rechazo y baja de equipos, `RevisionController` (confirmar, rechazar y dar de baja), `TrasladosController` y `LectorTraslados` (traslado a otra empresa y el equipo como era ese día), `LectorEquipos` (la única proyección a `EquipoDto`), `DatosEquipo` (instantáneas de identificación y ficha) y etiqueta de activo en SVG |
| `src/VitaeTech.Api/Historial` | Historial | Servicios por etapas, cambios de componente, correcciones, historial paginado (`LectorHistorial`) y parte interna |
| `src/VitaeTech.Api/Adjuntos` | Historial | Evidencias y foto: `NormalizadorArchivos` (SkiaSharp), `IAlmacenAdjuntos` (PostgreSQL) y descargas |
| `src/VitaeTech.Api/Informes` | Informes (servicio de PDF) | PDF del historial y de la orden de servicio con SkiaSharp: `MaquetaPdf` (líneas y páginas), `PapelPdf` (hoja, tintas y fuentes TTF incrustadas), `PiezasPdf` (datos del técnico, QR y texto marcado), `DiferenciasTexto` (la misma comparación de `diferencias.ts`) y `TextosPdf` (fechas en hora de Colombia) |
| `src/VitaeTech.Api/Privacidad` | — | Aviso y política (`Textos/*.md`, borradores), `EdicionesPrivacidad` (huella de cada edición y si se vuelve a pedir), `PublicadorAvisos`, `ServicioAutorizaciones` y `ExigirAutorizacion` (403 al cliente que no ha autorizado). Borrado de datos: `SupresionesController`, `ServicioSupresiones` y `CamposConTexto` (cada columna de texto donde se busca y se tacha) |
| `src/VitaeTech.Api/Demo` | — | La demo (RF-22): `ModoDemo` (no arranca si la configuración es ambigua), `MarcaDemo`, `ReinicioDemo` (**borra su base**), `CompuertaDemo`, `EstadoDemo` (cupos) y `ConfiguracionDemo` (sus rutas y permisos, solo en modo demo). `Datos/DatosDeEjemplo.cs` son los datos que comparte con el seed |
| `src/VitaeTech.Api/Validacion` | — | `SinSecretos`: rechaza claves de licencia y contraseñas en textos libres. `EnlaceEnumSnakeCase`: enums de la URL en snake_case (`?estado=de_baja`). `VersionDesactualizada`: el 409 de quien edita con datos viejos |
| `src/VitaeTech.Api/OpcionesApp.cs` | — | `App:UrlFrontend` y su validación al arrancar |
| `src/VitaeTech.Api/OpcionesTecnico.cs` | — | `App:Tecnico:*`: datos del técnico que encabezan la orden de servicio y el PDF del historial, validados al arrancar |
| `src/VitaeTech.Api/PoliticaCors.cs` | — | CORS: solo el origen de `App:UrlFrontend`, con credenciales |
| `src/VitaeTech.Api/CabecerasDeSeguridad.cs` | — | `nosniff` en todas las respuestas y `no-store` en `/api` |
| `src/VitaeTech.Api/Documentacion` | — | Configuración de Swagger |
| `tests/VitaeTech.Api.Tests` | — | Pruebas de integración con PostgreSQL real |
| `scripts/certificado-local.mjs`, `docker-compose.red-local.yml` | — | https en la red local para probar desde un celular (`docs/probar-desde-el-celular.md`) |
| `docs/banner`, `docs/etiqueta` | — | Generadores en Node del banner y de los textos en trazos de la etiqueta (`TrazosEtiqueta.cs`) |
| `web/src/api`, `web/src/sesion` | SPA | Cliente de la API (token en memoria, renovación única, `pedirArchivo` para archivos protegidos), estado de la sesión, rutas que piden sesión y `?volver=` seguro |
| `web/src/api/contrato.gen.ts`, `contrato.ts`, `web/scripts/contrato-api.mjs` | SPA | Los tipos de la API generados desde `swagger.json` y su comparación con `tipos.ts` al compilar. La CI falla si el generado quedó viejo |
| `web/src/arranque` | SPA | Capa C: recuadro de arranque y pantallas del sistema (carga, sin conexión, error, 404, vacío) |
| `web/src/componentes`, `paginas`, `tema` | SPA | Base: campos y controles, botones, avisos, marcos, recorrido del servicio, línea de vida (el detalle de cada tipo de evento en `lineaDeVida/`, con las acciones de cada servicio y la parte interna del admin) e imágenes con token; páginas (panel del técnico en `/panel`, lista, "Por revisar" y ficha en `/equipos/:codigo`, la ruta del QR); tema oscuro y claro |
| `web/src/componentes/CampoFecha.tsx`, `Calendario.tsx`, `CampoFechaHora.tsx`, `web/src/utilidades/fechas.ts` | SPA | Toda fecha se pide aquí: se escribe como dd/mm/aaaa o se elige en el calendario propio; con el dedo, el del teléfono. Nunca `type="date"` en otro archivo (`diseno.test.ts`) |
| `web/src/paginas/acciones` | SPA | Una página por acción bajo `/equipos/:codigo/…` (alta en `/equipos/nuevo`): confirmar (y ajustar y confirmar), rechazar, baja, abrir servicio, etapa siguiente, evidencia, foto, parte interna, traslado (`Trasladar.tsx`) y correcciones (`Correcciones.tsx`: datos del equipo, etapa y cambio; `periodoAnterior.ts`: avisa si el registro es de cuando el equipo era de otra empresa). Las del admin no existen para el cliente |
| `web/src/paginas/administracion` | SPA | Solo admin, bajo `/administracion`: empresas, usuarios (una página por archivo en `usuarios/`; la app solo crea clientes), membresías y enlace de invitación (solo en memoria, nunca guardado) |
| `web/src/paginas/administracion/borrados` | SPA | Borrar los datos de una persona: solicitud, búsqueda, archivos, cuenta y constancia. Lo buscado vive solo en memoria |
| `web/src/paginas/Autorizar.tsx`, `Privacidad.tsx` | SPA | Lo que ve un cliente sin autorización, en la dirección a la que iba, y la política pública en `/privacidad`, con su índice (`politica.ts`). `TextoLegal.tsx` pinta los textos sin interpretar HTML. Los resúmenes de `Consentimiento.tsx` y `Privacidad.tsx` se revisan con cada edición nueva: `politica.test.js` lo exige |
| `web/src/demo` | SPA | Lo que solo existe compilando con `--mode demo` (`ES_DEMO`): aviso fijo, entrada por papel con la etiqueta de un equipo, y lo no disponible |
| `web/src/partes.ts` | SPA | Las partes que se descargan al abrirlas (administración y formularios) y `ErrorDeDescarga` |
| `web/src/utilidades` | SPA | `useConsulta`, `useArchivo` (URL `blob:` que se liberan), `useFormulario` con borrador por persona en `sessionStorage` (`borrador.ts`, se borra al cerrar sesión), `vigencia.ts` (qué hacer si los datos cambiaron mientras se escribía), `usePasos`, `diferencias.ts` (comparación palabra por palabra de las correcciones) y formatos iguales a los del PDF (hora de Colombia) |
| `web/src/estilos.css`, `web/public/fuentes` | SPA | Paleta y tokens por tema; fuentes woff2 autoalojadas con sus licencias |
| `web/e2e` | — | Punta a punta con una API y una base propias (`scripts/e2e.mjs`, `docker-compose.e2e.yml`), que se borran al terminar (criterio de salida de la Fase 4) y revisión AA (propia y con axe-core); las credenciales salen del seed |
| `docs/recuperar-el-acceso-del-tecnico.md` | — | Cómo genera su enlace el técnico que olvidó la contraseña, hasta la Fase 6 |
| `docs/demo.md` | — | Cómo verla en local, sus límites y por qué no puede borrar una base real |
| `docs/borrar-los-datos-de-una-persona.md` | — | Qué hace el técnico cuando alguien pide borrar sus datos, también fuera de la app |
| `docs/guia-de-estudio.md` | — | Guía para explicar el proyecto (entrevista y sustentación): si cambia algo que describe, se actualiza |
| `docs/trazabilidad.md` | — | Cada requisito del mapa, dónde se cumple y qué prueba lo demuestra: se actualiza al completar uno |
| `web/src/diseno.test.ts` | — | Reglas de diseño con prueba: sin colores sueltos, capa C solo en `arranque`, sin rojo, movimiento reducido |

## Reglas técnicas que no se rompen

- **El aislamiento por empresa vive solo en los filtros globales de `VitaeDbContext`.** Ningún controlador filtra
  por empresa a mano. El admin ve todo porque `ContextoUsuarioHttp` le da alcance `Total` de forma explícita; sin
  usuario o con rol desconocido el alcance es `Ninguno` (no se ve nada).
- **Cada evento y cada adjunto guarda su `EmpresaId`**, la que tenía el equipo cuando pasó, y un trigger lo comprueba. Un cliente lo ve si es
  de esa empresa y ella sigue teniendo el equipo. Una corrección o una evidencia de un registro anterior hereda la de ese registro.
- **Traslado:** el origen, el destino y el motivo viven en `traslado_reservado`, solo para el admin. Todo PDF es de una sola empresa,
  también si lo saca el admin (`Recorte` en `LectorHistorial`). Una pieza movida nunca dice el código de un equipo de otra empresa.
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
- **La única excepción es borrar un dato personal**, con una solicitud abierta (tabla `supresion`). El trigger `vitae_solo_tachar` solo acepta
  cambiar el fragmento por `Supresion.Marca` y escribe la constancia. Una columna de texto nueva va en `CamposConTexto` y en su trigger, o
  `SupresionesTests` falla. El fragmento va siempre como parámetro: nunca en el SQL, la URL, un mensaje ni un registro.
- **Lo que reemplaza o decide algo exige la versión que se estaba viendo** (`versionEquipo`, o `version` en empresas y usuarios):
  400 si falta, 409 `version_desactualizada` si es vieja. `PantallaViejaTests` obliga a declarar cada ruta que escribe. En la app,
  el formulario pasa `vigencia` a `useFormulario` y compara contra `formulario.partida`, nunca contra lo recién cargado.
- **Un cliente sin autorización vigente no recibe nada:** 403 `autorizacion_pendiente` en toda ruta con sesión que no lleve
  `[SirveSinAutorizacion]`. Al técnico no se le pide. Si cambia un texto de `Privacidad/Textos`, va una edición nueva en
  `EdicionesPrivacidad.cs`, que dice si se vuelve a pedir. Lo publicado no se cambia. El NIT, el teléfono, el domicilio y la dirección del
  técnico solo se muestran si se activa cada `App:Tecnico:Mostrar…`.
- **El reinicio de la demo nunca puede tocar otra base.** Sus cinco barreras están en `docs/demo.md`, y cada una tiene su prueba en `BarrerasDemoTests`: no se
  quita ni se afloja ninguna. Toda ruta que no sea GET lleva `[EnDemo(…)]`; una tabla nueva va en la lista de triggers de `TRUNCATE`.
- Los archivos se validan por sus primeros bytes y las imágenes se vuelven a codificar sin metadatos. Las descargas
  llevan `nosniff`, CSP `default-src 'none'; sandbox` y `no-store`.
- Advertencias = errores; `dotnet format --verify-no-changes` debe pasar. En `web/`, `npm run lint` falla con
  advertencias y `npm run build` incluye el typecheck.
- **Frontend: el token de acceso solo en memoria y nunca dos renovaciones a la vez.** La API revoca todas las sesiones
  si recibe un refresh usado hace más de 10 segundos (`ServicioAutenticacion.MargenReintento`): toda petición con sesión pasa por `pedir` o `renovarSesion` de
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
npm run contrato                                # tras cambiar un DTO: regenera contrato.gen.ts (API en API_DESTINO)
npm run demo                                    # la demo en http://localhost:5180, con su propia base (npm run demo -- 3: cada 3 minutos)
npm run e2e                                     # punta a punta y AA, con su propia API y base: Docker y Chrome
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
| **Base** | Todas las pantallas, tema oscuro (por defecto) y claro. Fondo gris neutro, Instrument Sans, acento azul, encabezado azul con la marca y pie gris. | Sellos, papel con copias, VT323 (salvo el nombre de la marca, también en los PDF), rojo, iconos médicos. |
| **C. Arranque** (la voz del sistema) | Banner del README, pantalla de carga, errores del sistema (500, sin conexión, 404). Recuadro azul BIOS con VT323 y doble borde. | Fichas, formularios, tablas, listas y búsquedas vacías, errores de validación, documentos impresos. |
| **B. Orden de servicio** (lo que se imprime y se firma) | Orden de servicio al recibir un equipo, PDF del historial para el cliente, sellos EN CURSO y ENTREGADO, número consecutivo en rojo, la placa "VT" con el nombre de la marca. Tres copias (cliente, técnico, archivo) en papel blanco, cada una con su franja de color. | Pantallas de la app. El papel con copias y los sellos solo existen en esos documentos. |
| **A. Historia clínica** (el vocabulario) | Nombres de las etapas de un servicio: Ingreso, Diagnóstico, Tratamiento, Entrega. Etiqueta de activo plateada con QR, código VT y serial, y la placa plateada del código VT en las tarjetas de equipos. | Electrocardiogramas, monitores de pulso, cruces o iconos de hospital. |

- A es vocabulario: sus palabras pueden aparecer donde haga falta (por ejemplo "Etapa: Ingreso" en una orden), pero
  su único elemento visual es la etiqueta de activo y su placa (`Placa.tsx`): el código VT en las tarjetas de equipos, en las
  listas y en el panel, y la "VT" de la marca en el encabezado. No responde al cursor ni parece un botón. En ningún otro lugar.
- **Dos niveles que no se mezclan.** La *línea de vida del equipo* lista todos sus eventos en el tiempo, como en el
  ER: alta (registro del equipo), servicios, cambios de componente, traslados, correcciones y baja. Las *etapas de un
  servicio* (Ingreso, Diagnóstico, Tratamiento, Entrega) viven dentro de cada evento de tipo servicio. En la ficha, la
  línea de vida lista los eventos, cada uno con su icono y un resumen, y solo el servicio en curso empieza abierto. En qué va
  un servicio se ve en `RecorridoServicio`; "Lleva N días" solo lo ve el técnico.
- La última etapa se llama **Entrega**, no "Alta": "alta" ya es el evento que registra el equipo. El botón que cierra
  un servicio dice "Registrar entrega".
- Los sellos usan el mismo azul y se distinguen por texto y borde: **EN CURSO** con borde simple (etapas Ingreso,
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
| `--bios-texto` / `--bios-resaltado` | `#C0C0C0` / `#FFFF55` | Texto y foco dentro de la BIOS; el gris es también el fondo del pie en el tema claro y su texto en el oscuro | `#FFFF55` con el azul 11,61:1; azul sobre el gris 6,81:1 |
| `--pie-oscuro` | `#2A2E33` | Fondo del pie en el tema oscuro | `#C0C0C0` encima 7,51:1; foco `#8596FF` 5,08:1 |
| Neutros oscuros | `#141619` fondo, `#1B1E22` panel, `#ECEEF0` texto, `#A3A9B1` secundario, `#6B727B` borde de control | Base oscura | Texto 15,58:1; secundario 7,06:1; borde 3,44:1 |
| Neutros claros | `#F6F6F4` fondo, `#FFFFFF` panel, `#1A1C1F` texto, `#5B616A` secundario, `#767C84` borde de control | Base clara | Texto 17,08:1; secundario 5,77:1; borde 3,89:1 |
| Fuerza de la contraseña | Oscuro: `#F0A04B`, `#D6C04A`, `#4FC3B5` y el acento. Claro: `#B45309`, `#7D6B00`, `#0F766E` y el acento | Solo la barra de la contraseña, siempre con su texto | Contra el panel, el peor: 6,22:1 en oscuro y 5,02:1 en claro |
| Papel | `#FFFFFF`; tinta `#1A1C1F`, secundaria `#4A4F57`; franjas de copia: cliente `#0018A8`, técnico `#8F6A00`, archivo `#A3346B` | Solo documentos de B | Tinta 17,08:1 y secundaria 8,24:1 sobre blanco; franjas 12,38:1, 4,97:1 y 6,44:1 |
| Plata | `#E8ECF0`, `#C9D0D8`, `#AEB6C0`, `#D9DEE4`; texto `#1B2129` | La etiqueta de activo y la placa; `#C9D0D8` es además el texto secundario del encabezado | Texto 7,91:1 en la zona más oscura; `#C9D0D8` sobre el azul 7,96:1 |

- El rojo no se usa para errores ni alertas. Los errores de validación van con icono, texto y borde en los colores de
  la base, ligados al campo con `aria-describedby` y anunciados con `aria-live`; los del sistema, en el recuadro de C.
- Lejos de los acentos de los otros proyectos: Moss (verde musgo), Nexus (coral), Taste (violeta), portafolio
  (dorado y grafito). Colores siempre como tokens, nunca hex sueltos en componentes.

### Tipografía

Máximo tres familias, todas con licencia OFL y **autoalojadas** (woff2 dentro del proyecto, nada de Google Fonts):

- **Instrument Sans:** toda la interfaz y los textos impresos de la orden. Base de 16 px, líneas de menos de ~80
  caracteres.
- **VT323:** es para la voz del sistema (los momentos de C) y para el nombre de la marca, nada más. El nombre va en el
  encabezado y, con la versión, en el pie, siempre con `NombreMarca.tsx` y a 25 px: a ese tamaño cada píxel de la fuente mide
  1 × 2 px exactos. Sin negrita ni espaciado, que lo desenfocan. Nunca en textos largos, menús, botones, títulos ni formularios.
- **IBM Plex Mono:** seriales, QR, códigos VT y campos llenos de la boleta.

La guía maestra pide una o dos familias; tres es una decisión explícita del dueño (ver `docs/decisiones.md`).

### Reglas generales

- **Tarjetas:** cada bloque de contenido va en una tarjeta con fondo de panel sobre la página, siempre con `TARJETA`
  (`web/src/componentes/tarjeta.ts`). Un recuadro solo con borde se lee como un documento, sobre todo en el tema claro.
- **Encabezado:** barra en azul Vitae en los dos temas, con la placa "VT", el nombre de la marca y la navegación en Instrument
  Sans. La sección activa va en negrita y con la línea y el punto de la línea de vida, en blanco. Sin doble borde, que es de C.
  Es la misma barra en el inicio de sesión.
- **Pie:** el completo (`PieCompleto`, con los enlaces legales) en las páginas públicas y el delgado dentro de la app. El delgado es una barra gris al final de cada página, no fija (gris del banner en el tema claro, `--pie-oscuro` en el oscuro), con "Vitae Tech v" y la versión de `package.json`. A la derecha,
  el enlace "Privacidad", en Instrument Sans. Las pantallas del sistema a página completa no llevan ni encabezado
  ni pie.
- **Ancho:** el contenido va centrado (`Columna` en `Marcos.tsx`), y las páginas no ponen su propio ancho máximo. Los campos cortos van en
  `Columnas`, de a dos por fila desde 640 px. La ayuda de un campo va debajo de la caja, con `aria-describedby`; el error, después. En computador los botones de `Formulario` se quedan a la vista, salvo con `leerAntes`.
- **Ejemplos:** siempre con `VT-EJEMPLO1`, un código que ningún equipo puede tener (`ejemplos.test.js`).
- **Panel:** cada sección empieza con su título (borde a la izquierda, icono, nombre y cuántos hay), que en el celular se queda
  arriba al bajar. Un título no se rellena, porque parecería un botón. "Por revisar", que pide una acción, se destaca con borde
  grueso, icono y contador en el acento, solo si tiene equipos. El relleno de los botones es para la acción de cada tarjeta:
  "Registrar equipo" va con borde en el panel y es el principal en la página Equipos. En el celular, el botón de cada tarjeta
  ocupa todo el ancho.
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

Fase 4 publicada el 2026-12-23: `v0.4.0` en `main`, con tag y release. Sus dos criterios de salida los cumplió el dueño desde su celular: escanear el QR (2026-12-20) y un servicio completo con foto,
la vista de la clienta, el PDF y el aislamiento (2026-12-23). El segundo está automatizado en `web/e2e/servicio-completo.e2e.js`.

**Fase 5 en curso**, con el plan aprobado el 2026-12-26 (resumen en decisiones) y en cuatro tandas; al final de cada una se para y se
reporta. Tanda A, aprobada en `feat/fase-5-tanda-a` y sin unir a `main`: contrato con la API, pie oscuro y edición desde una pantalla
vieja.

Tanda B, aprobada por el dueño el 2026-12-26 en `feat/fase-5-tanda-b` (sale de la A) y sin unir: cada evento sabe de qué empresa es, y el traslado (RF-20). La
base del dueño ya tiene `VersionDeEmpresaYUsuario` y `EmpresaEnElHistorial` (2026-12-26, con su OK y una copia fuera del repo).
`Traslado`, aplicada el mismo día con otra copia. El dueño confirmó las tres reglas del traslado y pidió dos avisos en la app, ya hechos.

De su prueba salieron tres arreglos, ya hechos en la misma rama. Probó el equipo trasladado en el
computador, con Andrés y con Laura.

Tanda C (aviso, autorización y borrado de datos), aprobada por el dueño el 2026-12-29 en `feat/fase-5-tanda-c` (sale de la B) y sin unir.
Ya probó el enlace de invitación usado.

Tanda D1 (diseño, contraseñas, política pública y ajustes del borrado), aprobada por el dueño el 2026-12-29 en `feat/fase-5-tanda-d1` (sale de
la C), con los ajustes que pidió ya hechos y sin unir. `MedioDeLaSolicitud` está aplicada a su base desde ese día, con su OK, otra copia y un
ensayo.

Tanda D2 (demo y cierre), aprobada por el dueño el 2026-12-29 en `feat/fase-5-tanda-d2` (sale de la D1), con los ajustes que pidió ya hechos y sin unir. `MarcaDemo` está
aplicada a su base desde ese día, con su OK, otra copia y un ensayo, y su app de siempre (5173 y 8080) ya corre con la D2.

**Siguiente:** que el dueño revise el calendario; después, unir las cinco ramas de la fase, el tag y el release `v0.5.0`, con su OK.

Pendientes ya anotados en [docs/decisiones.md](docs/decisiones.md):

- Fase 6: recuperar la contraseña por correo (RF-02, hoy parcial: solo por enlace), CSP de la app, `ForwardedHeaders` detrás
  de un proxy para que el límite de intentos vea la IP real, y qué hacer con Swagger en producción (`swagger.json` nombra
  los campos internos).
- Fase 6, regla del dueño (2026-12-29): con datos reales, las migraciones no se aplican solas al arrancar. Primero, copia de seguridad
  comprobada y su aprobación. Hoy solo se aplican solas en Development (`BaseDatos:AplicarMigraciones`) y en la demo.
- Fase 6, decisión del dueño (2026-12-29): las pruebas desde el celular (escanear la etiqueta del equipo trasladado y el calendario del teléfono).
- Del repaso no queda nada: el 24 (carga por partes) se cerró en la D2.
