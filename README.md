<img src="docs/img/banner.svg" width="100%" alt="Vitae Tech v0.1.0. Progreso: Fase 1, Autenticación, roles y aislamiento: completa. Fase 2, Por definir: pendiente. Fase 3, Historial y eventos: pendiente. Fase 4, Informes PDF: pendiente. Fase 5, Privacidad, Ley 1581: pendiente. Fase 6, Frontend: pendiente. Verificado en la fase 1: login y refresh rotativo, roles admin y cliente, aislamiento por empresa, pruebas de integración, docker compose.">

[![CI](https://github.com/Sergio-Velandia/Vitae-Tech/actions/workflows/ci.yml/badge.svg)](https://github.com/Sergio-Velandia/Vitae-Tech/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10_LTS-0018A8)
![PostgreSQL 17](https://img.shields.io/badge/PostgreSQL-17-0018A8)
![Versión 0.1.0](https://img.shields.io/badge/versi%C3%B3n-0.1.0-0018A8)

# Vitae Tech

Vitae Tech es la hoja de vida digital de cada equipo de cómputo que atiende un técnico independiente. Registra qué
equipo es, a quién pertenece y todo lo que le ha pasado: alta, servicios, cambios de componente, traslados y baja.

El técnico administra a sus clientes, que pueden ser empresas o personas naturales, y su inventario. Cada cliente entra
a ver solo sus propios equipos. Ese aislamiento entre empresas es la base de seguridad del proyecto: vive en un solo
lugar, los filtros globales de la base de datos. Así, cualquier endpoint nuevo queda protegido sin hacer nada, y un
equipo de otra empresa responde como si no existiera.

Es un proyecto de grado construido en seis fases; el banner de arriba muestra el avance real. La primera, publicada
como v0.1.0, entrega el backend de autenticación (se detalla abajo). Las siguientes fases suman:

- la ficha técnica con etiqueta QR;
- el historial de eventos y la orden de servicio por etapas (Ingreso, Diagnóstico, Tratamiento y Entrega);
- los informes en PDF;
- la privacidad según la Ley 1581 de protección de datos;
- el frontend en React.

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
| `src/VitaeTech.Api/Empresas`, `Usuarios`, `Inventario` | Endpoints de administración y consulta |
| `tests/VitaeTech.Api.Tests` | Pruebas de integración |
| `docs/` | Decisiones y el banner de progreso |

## Documentación

- [Decisiones del proyecto](docs/decisiones.md): qué se decidió, cuándo y por qué.
- [Registro de cambios](CHANGELOG.md).
- El banner se regenera con `node docs/banner/generar.js` después de cambiar el estado de una fase en ese archivo.

## Licencia

Por decidir.
