<img src="docs/img/banner.svg" width="100%" alt="Vitae Tech v0.5.0. Progreso: Fase 1, Base y acceso: completa. Fase 2, Inventario: completa. Fase 3, Historial: completa. Fase 4, Vistas y PDF: completa. Fase 5, Legal y pulido: completa. Fase 6, Publicación: pendiente. Fase 7, Reportes en Power BI: pendiente. Fase 8, Automatizaciones con n8n: pendiente. Verificado en la fase 5: traslado entre empresas, aviso y autorización, borrado de datos, cambios que no se pisan, demo que se reinicia, accesibilidad AA medida.">

[![CI](https://github.com/Sergio-Velandia/Vitae-Tech/actions/workflows/ci.yml/badge.svg)](https://github.com/Sergio-Velandia/Vitae-Tech/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10_LTS-0018A8)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-0018A8)
![Versión 0.5.0](https://img.shields.io/badge/versi%C3%B3n-0.5.0-0018A8)

# Vitae Tech

Vitae Tech es la hoja de vida digital de cada equipo de cómputo que atiende un técnico independiente. Registra qué
equipo es, a quién pertenece y todo lo que le ha pasado: alta, servicios, cambios de componente, correcciones y baja.

El técnico administra a sus clientes, que pueden ser empresas o personas naturales, y su inventario. Cada cliente entra
a ver solo sus propios equipos. Ese aislamiento entre empresas es la base de seguridad del proyecto: vive en un solo
lugar, los filtros globales de la base de datos. Así, cualquier endpoint nuevo queda protegido sin hacer nada, y un
equipo de otra empresa responde como si no existiera.

![Ficha de un portátil ficticio en la app, en tema oscuro: el código VT-TREB0001, el estado Activo, el servicio en curso con su recorrido de cuatro etapas y los botones "Registrar tratamiento" y "Agregar evidencia", la etiqueta de activo plateada con su QR, la foto y los datos del equipo.](docs/img/app-ficha.png)

![La app en un celular, en tres pantallas: la ficha del equipo con el servicio en curso arriba, el formulario del Tratamiento y, en tema claro, la línea de vida de una clienta, con un icono por evento y el servicio en curso abierto.](docs/img/app-celular.png)

Es un proyecto de grado construido en ocho fases; el banner de arriba muestra el avance real. El MVP que se sustenta
como trabajo de grado son las fases 1 a 6; la 7 y la 8 son extensiones posteriores.

| Fase | Qué entrega | Estado |
|---|---|---|
| 1. Base y acceso | Autenticación, roles y aislamiento entre empresas | hecha, v0.1.0 |
| 2. Inventario | Ficha técnica, alta revisada por el técnico, invitaciones y etiqueta de activo con QR | hecha, v0.2.0 |
| 3. Historial | Servicios por etapas (Ingreso, Diagnóstico, Tratamiento y Entrega), cambios de componente, correcciones, evidencias y parte interna | hecha, v0.3.0 |
| 4. Vistas y PDF | Las pantallas de la aplicación y los informes en PDF | hecha, v0.4.0 |
| 5. Legal y pulido | Privacidad según la Ley 1581 de protección de datos y traslado de equipos entre empresas, borrado de datos y demo | hecha, v0.5.0 |
| 6. Publicación | Despliegue y recuperación de la contraseña por correo | pendiente |
| 7. Reportes en Power BI | Extensión | pendiente |
| 8. Automatizaciones con n8n | Extensión | pendiente |

## Qué hace la Fase 1

Solo backend: la base de seguridad sobre la que se monta todo lo demás.

- **Inicio de sesión con JWT** y refresh token rotativo. Si alguien reutiliza un refresh token ya usado, se cierran
  todas las sesiones de ese usuario. Desde la Fase 4 el refresh viaja en una cookie HttpOnly que el JavaScript de la
  página no puede leer, y hay cierre de sesión.
- **Dos roles.** El admin (el técnico) administra empresas, usuarios, membresías y equipos. El cliente solo consulta
  los equipos de las empresas a las que pertenece.
- **Aislamiento entre empresas** en un único lugar: filtros globales de EF Core. Un equipo de otra empresa responde
  404, nunca 403, para no revelar que existe.
- **Pruebas de integración** contra PostgreSQL real (Testcontainers), incluidas las que fallan si el aislamiento se
  rompe.

```mermaid
flowchart LR
    A[Admin<br>el técnico] -->|administra| E[Empresas]
    A -->|administra| U[Usuarios y membresías]
    A -->|administra| Q[Equipos]
    C[Cliente] -->|pertenece por membresía a| E
    C -->|consulta solo los de sus empresas| Q
```

Texto del diagrama: el admin administra empresas, usuarios, membresías y equipos. El cliente pertenece a una o más
empresas por medio de membresías y solo consulta los equipos de esas empresas.

## Qué hace la Fase 2

El inventario: cada equipo entra con su ficha técnica y cada cambio de estado queda registrado como un evento.

- **Ficha técnica** de cada equipo: tipo, serial o código interno, procesador, memoria, almacenamiento, sistema
  operativo, uso principal y datos opcionales como garantía o ubicación. Rechaza valores que parecen claves de licencia
  o contraseñas.
- **Alta revisada por el técnico.** El cliente registra un equipo y queda pendiente; el admin lo confirma con la ficha
  completa o lo rechaza con un motivo. Los equipos que registra el admin entran activos. La baja también pide motivo.
- **Línea de vida.** Alta, confirmación, rechazo y baja quedan como eventos con fecha, autor y rol. Desde la Fase 3 se
  leen en `GET /api/equipos/{id}/historial`. PostgreSQL impide editar o borrar eventos, y borrar equipos o fichas. Si dos
  personas cambian el mismo equipo, la segunda no pisa a la primera: recibe 409 y la app le muestra qué cambió, sin perder lo
  que escribió.
- **Invitaciones.** El admin genera un enlace de un solo uso para que el cliente cree su contraseña; vence en 72 horas
  y generar uno nuevo anula el anterior. El técnico comparte el enlace: la app todavía no envía correos.
- **Límite de intentos.** El login se limita por correo + IP y, más alto, solo por IP, para que un error de clave no
  bloquee a toda una oficina que comparte IP. También se limitan la renovación de sesión y la aceptación de
  invitaciones. Al pasarse responde 429 con `Retry-After`.
- **Listados paginados** de equipos, empresas y usuarios, con `pagina` y `tamano` (máximo 100).
- **Etiqueta de activo** en SVG (`GET /api/equipos/{id}/etiqueta`) para imprimir a 60 × 30 mm: código VT, serial y un
  QR que abre la ficha del equipo en el frontend. No lleva datos internos.

```mermaid
stateDiagram-v2
    state "De baja" as DeBaja
    [*] --> Pendiente: el cliente registra
    [*] --> Activo: el admin registra
    Pendiente --> Activo: el admin confirma
    Pendiente --> Rechazado: el admin rechaza
    Pendiente --> DeBaja: baja con motivo
    Activo --> DeBaja: baja con motivo
```

Texto del diagrama: un equipo que registra el cliente queda pendiente y uno que registra el admin entra activo. El
admin confirma un pendiente (pasa a activo) o lo rechaza. Un equipo pendiente o activo puede darse de baja con un
motivo. Rechazado y de baja son estados finales.

## Qué hace la Fase 3

El historial: todo lo que le pasa a un equipo queda en su línea de vida, en orden y sin que nada se pueda borrar.

- **Servicios por etapas.** Cada servicio pasa por Ingreso, Diagnóstico, Tratamiento y Entrega, en ese orden y una vez
  cada una; "Registrar entrega" lo cierra. Lleva un número de orden consecutivo y empieza con lo que busca el cliente.
  Un equipo tiene como máximo un servicio abierto. Confirmar un equipo que registró el cliente abre su primer
  servicio. Un servicio que ya terminó se puede registrar completo de una vez.
- **Cambios de componente y de software** dentro del Tratamiento. Cada uno es un evento de la línea de vida y, si toca
  la ficha (memoria, disco, sistema operativo…), la ficha se actualiza en la misma operación.
- **Historial paginado** (`GET /api/equipos/{id}/historial`): la misma respuesta para el técnico y para el cliente,
  del evento más antiguo al más reciente.
- **Correcciones con motivo.** Lo registrado no se edita: una corrección guarda la versión anterior y la nueva del
  texto o la fecha de una etapa, de un cambio de componente o de los datos del equipo. El cliente ve qué se corrigió y
  por qué. "Asignado a" se guarda aparte, nunca dentro de las versiones.
- **Evidencias y foto.** Resultados de herramientas (PDF o texto), fotos y capturas en cada servicio, y una foto del
  equipo en su ficha. El tipo se comprueba por el contenido del archivo; las imágenes se reducen y pierden sus
  metadatos, incluido el GPS. Hasta 10 MB por archivo y 20 evidencias por servicio.
- **Parte interna solo para el técnico.** Notas, precio en pesos y minutos invertidos de cada evento, con versiones.
  Una prueba recorre todas las rutas de la API con la sesión de un cliente y falla si alguna la deja ver.

```mermaid
flowchart TB
    subgraph Linea["Línea de vida del equipo"]
        direction LR
        Alta --> Servicio --> Cambio["Cambio de componente"] --> Correccion["Corrección"] --> Baja
    end
    subgraph Etapas["Etapas de un servicio"]
        direction LR
        Ingreso --> Diagnostico["Diagnóstico"] --> Tratamiento --> Entrega
    end
    Servicio -.-> Etapas
```

Texto del diagrama: la línea de vida del equipo lista sus eventos en el tiempo: alta, servicios, cambios de componente,
correcciones y baja. Cada servicio tiene dentro sus etapas: Ingreso, Diagnóstico, Tratamiento y Entrega.

## Qué hace la Fase 4

La aplicación web, pensada primero para el celular, y los documentos en PDF.

- **Panel del técnico:** los equipos por revisar, los servicios en curso con el botón de la etapa que sigue y los equipos
  con más de seis meses sin servicio, para abrirles uno.
- **Lista de equipos** separada por empresa, con el estado y el último servicio de cada uno. El técnico busca por código,
  serial, marca, modelo, empresa o a quién está asignado; el cliente, por código.
- **Ficha del equipo**, la página que abre el QR: el servicio en curso con su recorrido, los datos, la etiqueta, la foto y la
  línea de vida.
  Cada quien ve lo que su rol permite.
- **Trabajo del técnico desde la ficha:** revisar un equipo, abrir un servicio, registrar sus etapas y cambios de
  componente, subir evidencias, guardar la parte interna, corregir con motivo y dar de baja.
- **Administración:** empresas, clientes y enlaces de invitación.
- **PDF del historial** para el cliente: los datos del técnico, un resumen de los servicios, el QR que abre la ficha y la línea
  de vida completa, con lo corregido a la vista.
- **PDF de la orden de servicio** para firmar, con copias para el cliente, el técnico y el archivo.
- **Alta corta para el cliente:** qué equipo es y qué le pasa, en una página. El técnico completa la ficha al confirmar.
- **Sin perder lo escrito.** Un formulario a medias se guarda en la pestaña hasta enviarlo o cerrar sesión.
- **Accesibilidad AA** comprobada en la CI con la app real: contraste, teclado, foco, tamaño de los botones, movimiento
  reducido y las reglas A y AA de axe-core, en tema oscuro y claro.

![Panel del técnico, con el encabezado azul de la marca y un buscador. Debajo, tres listas de tarjetas de equipos ficticios, cada una con su cantidad: "Por revisar", destacada con el color de acento, "Servicios en curso", con el recorrido de cuatro etapas, y "Más de seis meses sin servicio".](docs/img/app-panel.png)

<img src="docs/img/orden-de-servicio.png" width="460" alt="Una orden de servicio en PDF, con datos ficticios y en una sola página: la marca y los datos del técnico, número de orden en rojo, sello ENTREGADO con borde doble, cliente y equipo, lo registrado en Ingreso, Diagnóstico, Tratamiento y Entrega, y el espacio para las dos firmas.">

## Qué hace la Fase 5

- **Traslado de un equipo a otra empresa.** La nueva ve el diagnóstico del traslado y lo que pase después; nada de lo anterior. El
  técnico conserva todo y puede sacar el PDF del periodo de la empresa que lo entregó.
- **Privacidad.** Política pública en `/privacidad`, aviso corto y autorización con una casilla que nunca viene marcada. Sin
  autorización vigente, la API no le entrega datos a un cliente. Los textos son borradores, pendientes de revisión por una persona calificada.
- **Borrado de datos personales.** El técnico busca el dato en todos los textos y tacha solo ese fragmento. El historial sigue completo
  y queda constancia de quién lo hizo y cuándo, sin guardar lo borrado.
- **Nadie pisa lo de otro.** Si alguien cambió un equipo mientras lo editabas, la app muestra qué cambió y conserva lo que escribiste.
- **Contraseñas** de 12 caracteres o más, sin exigir símbolos. Las fáciles de adivinar se rechazan, y se dice por qué.
- **Demo que se reinicia sola,** con su propia base y sin contraseñas: [docs/demo.md](docs/demo.md).

## Probarlo en local

Necesitas Docker.

```bash
cp .env.example .env        # pon tus propios valores; JWT_CLAVE con openssl rand -base64 48
docker compose up --build
```

Abre <http://localhost:8080/swagger>. La documentación explica el recorrido: `POST /api/auth/login`, copiar el
`tokenAcceso` de la respuesta, pulsar **Authorize** y pegarlo. En desarrollo la base se llena con datos ficticios;
los usuarios de prueba están en [`SeedDesarrollo.cs`](src/VitaeTech.Api/Datos/SeedDesarrollo.cs).

El frontend se levanta aparte. Necesita Node.js 24 LTS, 24.15 o posterior: la versión está fijada en `web/.nvmrc` y en
`engines` de `web/package.json`, y npm se niega a instalar con otra (`nvm use` o `fnm use` dentro de `web/` la toman del
`.nvmrc`).

```bash
cd web
npm ci
npm run dev                 # http://localhost:5173; reenvía /api a la API en http://localhost:8080
```

Más detalles en [web/README.md](web/README.md).

Para abrir la API y el frontend desde un celular en la misma red Wi-Fi (y escanear el QR de una etiqueta), sigue
[Probar desde el celular](docs/probar-desde-el-celular.md): certificado https local con mkcert,
`docker-compose.red-local.yml` y `npm run dev:red`.

Para ver la demo, con su propia base y sin configurar nada: `npm run demo` dentro de `web/`, en <http://localhost:5180>.

![Swagger de Vitae Tech en tema oscuro: encabezado azul tipo pantalla de arranque con el título Vitae Tech API 0.5.0, el texto "Fase 5 de 8: legal y pulido" y los pasos para probarla, el botón Authorize y el grupo Autenticación.](docs/img/swagger.png)

![Respuesta 200 de GET /api/equipos/{id}/historial en Swagger, con la sesión de una clienta ficticia: dentro de un servicio se ven la etapa Diagnóstico, marcada como corregida, con el diagnóstico y la solución propuesta, y la etapa Tratamiento con lo que se hizo y por qué. No aparece ningún campo de la parte interna. Entre las cabeceras están no-store y nosniff.](docs/img/swagger-respuesta.png)

## Configuración

La API se configura con variables de entorno; los secretos nunca van en el repositorio.

| Variable | Qué es |
|---|---|
| `ConnectionStrings__Postgres` | Cadena de conexión a PostgreSQL. |
| `Jwt__Clave` | Clave para firmar los JWT, mínimo 32 caracteres aleatorios. |
| `App__UrlFrontend` | Dirección pública del frontend. Con ella se arman los enlaces de invitación y el QR de la etiqueta, y es el único origen que CORS acepta. Obligatoria fuera de Development; en Production la API no arranca si falta o apunta a `localhost`. En Development vale `http://localhost:5173`. |
| `App__Tecnico__NombreComercial` | Nombre comercial del técnico. Encabeza la orden de servicio, junto con los tres datos siguientes. Obligatorio, de 2 a 100 caracteres. |
| `App__Tecnico__Telefono` | Teléfono de contacto del técnico. Obligatorio: números, espacios, paréntesis, guiones y un + inicial. |
| `App__Tecnico__Correo` | Correo de contacto del técnico. Obligatorio. |
| `App__Tecnico__Nit` | Opcional. NIT o RUT del técnico: números, letras, puntos y guiones. |
| `App__Tecnico__Domicilio`, `App__Tecnico__Direccion` | Opcionales. Ciudad y dirección del técnico, solo para la política de privacidad. |
| `App__Tecnico__MostrarNit`, `MostrarTelefono`, `MostrarDomicilio`, `MostrarDireccion` | Opcionales (`false` por defecto). La política es pública y solo dice el nombre comercial y el correo. Cada una agrega su dato. |
| `Invitaciones__HorasVigencia` | Opcional. Horas que dura un enlace de invitación (72 por defecto). |
| `LimiteIntentos__AltasPorHora` | Opcional. Equipos que un cliente puede registrar por hora (20 por defecto). El técnico no tiene límite. |
| `LimiteIntentos__*` | Opcional. Ventana y cupos de los demás límites de intentos; los valores por defecto están en `appsettings.json`. |
| `Adjuntos__*` | Opcional. Tamaño máximo de un archivo, evidencias por servicio, lado máximo y megapíxeles de las imágenes; los valores por defecto están en `appsettings.json`. |
| `Demo__Habilitada` | Opcional (`false` por defecto). Convierte la API en la demo, que **borra su base cada cierto tiempo**. Pide `ConnectionStrings__Demo` y no arranca si también está `ConnectionStrings__Postgres`. Ver [docs/demo.md](docs/demo.md). |

Docker Compose arranca en Development y arma las dos primeras a partir de `.env`. Si falta una variable obligatoria o
tiene un valor no válido, la API no arranca y el mensaje dice cuál corregir. En Development, `App__UrlFrontend` y los
datos del técnico ya traen valores (los del técnico, ficticios). Con Docker Compose, tus datos de técnico van en `.env`
(ver `.env.example`), que nunca se sube al repositorio.

## Pruebas

```bash
dotnet test --solution VitaeTech.slnx   # levanta PostgreSQL 17 con Testcontainers: requiere Docker corriendo
cd web && npm test && npm run lint && npm run build   # frontend: pruebas (la API se simula), lint y build
cd web && npm run e2e                   # punta a punta y accesibilidad, con su propia API y base: requiere Docker y Chrome
```

Qué requisito cubre cada prueba: [docs/trazabilidad.md](docs/trazabilidad.md).

## Stack

API en ASP.NET Core sobre .NET 10 (LTS), con EF Core 10 y Npgsql contra PostgreSQL 17. Autenticación con JWT y
documentación con Swashbuckle. Pruebas con xUnit v3, WebApplicationFactory y Testcontainers. Se ejecuta con Docker
Compose y se verifica en GitHub Actions.

Frontend en React 19 con TypeScript, Vite, Tailwind CSS 4 y React Router; pruebas con Vitest, Testing Library y
Playwright con axe-core, y lint con oxlint. Fuentes autoalojadas: Instrument Sans, VT323 e IBM Plex Mono.

## Estructura

| Carpeta | Qué hay |
|---|---|
| `src/VitaeTech.Api/Dominio` | Entidades: empresa, usuario, membresía, equipo, eventos, etapas, evidencias y adjuntos |
| `src/VitaeTech.Api/Datos` | DbContext con los filtros de aislamiento, migraciones y datos de desarrollo |
| `src/VitaeTech.Api/Acceso` | Qué puede ver cada usuario (alcance por empresa) |
| `src/VitaeTech.Api/Autenticacion` | Login, refresh con cookie, cierre de sesión y `/api/auth/me` |
| `src/VitaeTech.Api/Empresas`, `Usuarios` | Empresas, usuarios, membresías e invitaciones |
| `src/VitaeTech.Api/Inventario` | Equipos, ficha técnica y etiqueta de activo |
| `src/VitaeTech.Api/Historial` | Servicios, cambios de componente, correcciones, historial y parte interna |
| `src/VitaeTech.Api/Adjuntos` | Evidencias y foto del equipo: validación, normalización y descarga |
| `src/VitaeTech.Api/Informes` | PDF del historial del equipo y de la orden de servicio |
| `src/VitaeTech.Api/Privacidad` | Aviso, política, autorización y borrado de datos personales |
| `src/VitaeTech.Api/Demo` | La demo: sus barreras, el reinicio, los permisos y los límites |
| `src/VitaeTech.Api/Validacion` | Regla que rechaza claves de licencia y contraseñas |
| `tests/VitaeTech.Api.Tests` | Pruebas de integración |
| `web/` | Frontend: cliente de la API, sesión, pantallas, tema y fuentes ([web/README.md](web/README.md)) |
| `scripts/` | Certificado https de desarrollo para probar desde un celular |
| `docs/` | Decisiones, el banner de progreso, el generador de los textos de la etiqueta y la guía para probar desde el celular |

## Documentación

- [Decisiones del proyecto](docs/decisiones.md): qué se decidió, cuándo y por qué.
- [Guía de estudio](docs/guia-de-estudio.md): cómo funciona por dentro, tema por tema, con preguntas de entrevista.
- [Trazabilidad](docs/trazabilidad.md): dónde se cumple cada requisito y qué prueba lo demuestra.
- [La demo](docs/demo.md): cómo verla y por qué no puede borrar una base real.
- [Borrar los datos de una persona](docs/borrar-los-datos-de-una-persona.md): qué hace el técnico, también fuera de la app.
- [Repaso de la Fase 4](docs/repaso-fase-4.md): qué funciona, qué falla y qué se propone.
- [Si el técnico olvida su contraseña](docs/recuperar-el-acceso-del-tecnico.md): cómo generar su enlace desde la base.
- [Registro de cambios](CHANGELOG.md).
- [Probar desde el celular](docs/probar-desde-el-celular.md): https en la red local.
- El banner se regenera con `node docs/banner/generar.js` después de cambiar el estado de una fase en ese archivo.

## Licencia

Por decidir.
