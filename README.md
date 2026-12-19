<img src="docs/img/banner.svg" width="100%" alt="Vitae Tech v0.2.0. Progreso: Fase 1, Base y acceso: completa. Fase 2, Inventario: completa. Fase 3, Historial: pendiente. Fase 4, Vistas y PDF: pendiente. Fase 5, Legal y pulido: pendiente. Fase 6, Publicación: pendiente. Fase 7, Reportes en Power BI: pendiente. Fase 8, Automatizaciones con n8n: pendiente. Verificado en la fase 2: ficha técnica, alta y revisión del admin, línea de vida protegida, invitaciones de un uso, límite de intentos, etiqueta de activo con QR.">

[![CI](https://github.com/Sergio-Velandia/Vitae-Tech/actions/workflows/ci.yml/badge.svg)](https://github.com/Sergio-Velandia/Vitae-Tech/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10_LTS-0018A8)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-0018A8)
![Versión 0.2.0](https://img.shields.io/badge/versi%C3%B3n-0.2.0-0018A8)

# Vitae Tech

Vitae Tech es la hoja de vida digital de cada equipo de cómputo que atiende un técnico independiente. Registra qué
equipo es, a quién pertenece y todo lo que le ha pasado: alta, servicios, cambios de componente, traslados y baja.

El técnico administra a sus clientes, que pueden ser empresas o personas naturales, y su inventario. Cada cliente entra
a ver solo sus propios equipos. Ese aislamiento entre empresas es la base de seguridad del proyecto: vive en un solo
lugar, los filtros globales de la base de datos. Así, cualquier endpoint nuevo queda protegido sin hacer nada, y un
equipo de otra empresa responde como si no existiera.

Es un proyecto de grado construido en ocho fases; el banner de arriba muestra el avance real. El MVP que se sustenta
como trabajo de grado son las fases 1 a 6; la 7 y la 8 son extensiones posteriores.

| Fase | Qué entrega | Estado |
|---|---|---|
| 1. Base y acceso | Autenticación, roles y aislamiento entre empresas | hecha, v0.1.0 |
| 2. Inventario | Ficha técnica, alta revisada por el técnico, invitaciones y etiqueta de activo con QR | hecha, v0.2.0 |
| 3. Historial | Servicios por etapas (Ingreso, Diagnóstico, Tratamiento y Entrega) y el resto de eventos del equipo | pendiente |
| 4. Vistas y PDF | Las pantallas de la aplicación y los informes en PDF | pendiente |
| 5. Legal y pulido | Privacidad según la Ley 1581 de protección de datos | pendiente |
| 6. Publicación | Despliegue | pendiente |
| 7. Reportes en Power BI | Extensión | pendiente |
| 8. Automatizaciones con n8n | Extensión: por ejemplo, la recuperación de contraseña por correo | pendiente |

## Qué hace la Fase 1

Solo backend: la base de seguridad sobre la que se monta todo lo demás.

- **Inicio de sesión con JWT** y refresh token rotativo. Si alguien reutiliza un refresh token ya usado, se cierran
  todas las sesiones de ese usuario.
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
- **Línea de vida.** Alta, confirmación, rechazo y baja quedan como eventos con fecha, autor y rol
  (`GET /api/equipos/{id}/eventos`). PostgreSQL impide editar o borrar eventos, y borrar equipos o fichas. Si dos
  personas revisan el mismo equipo a la vez, la segunda recibe 409.
- **Invitaciones.** El admin genera un enlace de un solo uso para que el cliente cree su contraseña; vence en 72 horas
  y generar uno nuevo anula el anterior. Por ahora el técnico comparte el enlace; el envío por correo llega con n8n.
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

## Probarlo en local

Necesitas Docker.

```bash
cp .env.example .env        # pon tus propios valores; JWT_CLAVE con openssl rand -base64 48
docker compose up --build
```

Abre <http://localhost:8080/swagger>. La documentación explica el recorrido: `POST /api/auth/login`, copiar el
`tokenAcceso` de la respuesta, pulsar **Authorize** y pegarlo. En desarrollo la base se llena con datos ficticios;
los usuarios de prueba están en [`SeedDesarrollo.cs`](src/VitaeTech.Api/Datos/SeedDesarrollo.cs).

![Swagger de Vitae Tech en tema oscuro: encabezado azul tipo pantalla de arranque con el título Vitae Tech API 0.1.0 y los pasos para probarla, el botón Authorize y los grupos Autenticación, Empresas y usuarios, e Inventario.](docs/img/swagger.png)

![Respuesta 200 de GET /api/equipos en Swagger: lista en JSON de equipos ficticios con empresa, código VT, tipo, marca, modelo, serial y estado.](docs/img/swagger-respuesta.png)

## Configuración

La API se configura con variables de entorno; los secretos nunca van en el repositorio.

| Variable | Qué es |
|---|---|
| `ConnectionStrings__Postgres` | Cadena de conexión a PostgreSQL. |
| `Jwt__Clave` | Clave para firmar los JWT, mínimo 32 caracteres aleatorios. |
| `App__UrlFrontend` | Dirección pública del frontend. Con ella se arman los enlaces de invitación y el QR de la etiqueta. Obligatoria fuera de Development; en Production la API no arranca si falta o apunta a `localhost`. En Development vale `http://localhost:5173`. |
| `Invitaciones__HorasVigencia` | Opcional. Horas que dura un enlace de invitación (72 por defecto). |
| `LimiteIntentos__*` | Opcional. Ventana y cupos del límite de intentos; los valores por defecto están en `appsettings.json`. |

Docker Compose arranca en Development y arma las dos primeras a partir de `.env`.

## Pruebas

```bash
dotnet test --solution VitaeTech.slnx   # levanta PostgreSQL 17 con Testcontainers: requiere Docker corriendo
```

## Stack

API en ASP.NET Core sobre .NET 10 (LTS), con EF Core 10 y Npgsql contra PostgreSQL 17. Autenticación con JWT y
documentación con Swashbuckle. Pruebas con xUnit v3, WebApplicationFactory y Testcontainers. Se ejecuta con Docker
Compose y se verifica en GitHub Actions.

## Estructura

| Carpeta | Qué hay |
|---|---|
| `src/VitaeTech.Api/Dominio` | Entidades: empresa, usuario, membresía, equipo |
| `src/VitaeTech.Api/Datos` | DbContext con los filtros de aislamiento, migraciones y datos de desarrollo |
| `src/VitaeTech.Api/Acceso` | Qué puede ver cada usuario (alcance por empresa) |
| `src/VitaeTech.Api/Autenticacion` | Login, refresh y `/api/auth/me` |
| `src/VitaeTech.Api/Empresas`, `Usuarios` | Empresas, usuarios, membresías e invitaciones |
| `src/VitaeTech.Api/Inventario` | Equipos, ficha técnica, eventos y etiqueta de activo |
| `src/VitaeTech.Api/Validacion` | Regla que rechaza claves de licencia y contraseñas |
| `tests/VitaeTech.Api.Tests` | Pruebas de integración |
| `docs/` | Decisiones, el banner de progreso y el generador de los textos de la etiqueta |

## Documentación

- [Decisiones del proyecto](docs/decisiones.md): qué se decidió, cuándo y por qué.
- [Registro de cambios](CHANGELOG.md).
- El banner se regenera con `node docs/banner/generar.js` después de cambiar el estado de una fase en ese archivo.

## Licencia

Por decidir.
