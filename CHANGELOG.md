# Registro de cambios

Todos los cambios importantes de Vitae Tech quedan aquí. El formato sigue
[Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y el proyecto usa
[versionado semántico](https://semver.org/lang/es/).

## [Sin publicar]

## [0.1.0] - 2026-12-15

Fase 1 de 6: autenticación, roles y aislamiento entre empresas. Solo backend.

### Agregado

- Inicio de sesión con JWT (`POST /api/auth/login`), renovación con refresh token rotativo (`POST /api/auth/refresh`)
  y datos del usuario actual (`GET /api/auth/me`).
- Detección de reuso del refresh token: si se presenta uno ya rotado, se revocan todas las sesiones del usuario.
- Mismo 401 y mismo mensaje para correo inexistente, clave incorrecta o cuenta inactiva.
- Roles admin y cliente. Cada petición comprueba que el usuario siga activo y con el mismo rol.
- Aislamiento entre empresas con filtros globales de EF Core; un recurso de otra empresa responde 404.
- Administración de empresas, usuarios, membresías y equipos (solo admin); consulta de equipos para clientes.
- Borrado lógico: eliminar una empresa o un usuario lo desactiva.
- Base de datos PostgreSQL 17 en snake_case, con enums guardados como texto y migraciones de EF Core.
- Datos ficticios de desarrollo.
- Swagger en español con autorización JWT, ejemplos y la identidad visual de Vitae Tech en tema claro y oscuro.
- Pruebas de integración con PostgreSQL real (Testcontainers), incluidas las de aislamiento.
- Docker Compose con la API y PostgreSQL; `.env.example` con las variables necesarias.
- Integración continua en GitHub Actions: compilación, formato y pruebas.
- README con el banner de progreso por fases y su generador (`docs/banner/generar.js`).
- Registro de decisiones en `docs/decisiones.md`.

[Sin publicar]: https://github.com/Sergio-Velandia/Vitae-Tech/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/Sergio-Velandia/Vitae-Tech/releases/tag/v0.1.0
