# Trazabilidad de los requisitos

Dónde se cumple cada requisito funcional del mapa del proyecto (RF-01 a RF-22) y qué prueba lo demuestra. Estado al
cierre de la Fase 5 (`0.5.0`).

Las pruebas de la API están en `tests/VitaeTech.Api.Tests` y corren contra PostgreSQL real. Las del frontend están junto
a cada página en `web/src` y simulan la API. Las de punta a punta (`web/e2e`) usan la app, la API y la base reales en
Chrome. Todas corren en la CI.

**Resumen:** 21 de 22 se cumplen. RF-02 se cumple a medias: la contraseña se recupera, pero no por correo.

## Requisitos funcionales

| Requisito | Quién | Dónde se cumple | Qué lo demuestra |
|---|---|---|---|
| **RF-01** Iniciar y cerrar sesión con correo y contraseña | Ambos | API: `Autenticacion/`. App: `/entrar` y "Cerrar sesión" | `AutenticacionTests`, `CookieSesionTests`, `LimiteIntentosTests`, `PoliticaContrasenaTests`; `politica.test.js` (los mismos casos), `Entrar.test.tsx`, `Navegacion.test.tsx` |
| **RF-02** Recuperar la contraseña por correo | Ambos | **Parcial.** El técnico genera un enlace de un solo uso y el cliente define otra contraseña. La app no envía correos: eso llega en la Fase 6 | `InvitacionesTests` (`Definir_la_contrasena_con_un_enlace_cierra_las_sesiones_abiertas`); `Invitacion.test.tsx`, `Administracion.test.tsx` |
| **RF-03** Crear una empresa o persona natural con sus datos de contacto | Admin | API: `Empresas/`. App: `/administracion/empresas` | `CrudAdminTests`; `Administracion.test.tsx` ("crea una empresa…") |
| **RF-04** Invitar usuarios cliente a una empresa | Admin | API: `Usuarios/`. App: `/administracion/usuarios` e `/invitacion` | `InvitacionesTests`, `CrudAdminTests`; `Administracion.test.tsx`, `Invitacion.test.tsx` |
| **RF-05** Desactivar el acceso de un cliente sin borrar su historial | Admin | API: `Usuarios/`. App: página del usuario | `CrudAdminTests` (`Desactivar_un_cliente_corta_su_acceso_y_conserva_su_historial`), `CicloDeVidaTests` (`Los_eventos_siguen_firmados_por_su_autor_aunque_este_desactivado`); `Administracion.test.tsx` |
| **RF-06** Registrar un equipo con su ficha | Admin | API: `Inventario/`. App: `/equipos/nuevo` | `FichaTecnicaTests`; `AltaYArchivos.test.tsx` |
| **RF-07** Dar de alta un equipo que queda pendiente de revisión | Cliente | Las mismas rutas, con la sesión del cliente | `CicloDeVidaTests` (`Cliente_da_de_alta_un_equipo_pendiente_y_el_admin_lo_confirma`, `El_cliente_registra_sin_serial_ni_ficha_y_el_tecnico_los_completa_al_confirmar`); `AltaYArchivos.test.tsx` ("…queda pendiente (RF-07)"); `web/e2e/alta-del-cliente.e2e.js` |
| **RF-08** Confirmar, corregir o rechazar un equipo pendiente | Admin | API: `Inventario/`. App: "Confirmar", "Ajustar los datos y confirmar" y "Rechazar" en la ficha | `CicloDeVidaTests`; `TrabajoDelTecnico.test.tsx`, `Correcciones.test.tsx` |
| **RF-09** Dar de baja un equipo como evento, con su motivo | Ambos | API: `Inventario/`. App: "Dar de baja el equipo" | `CicloDeVidaTests` (`Baja_sin_motivo_responde_400_y_la_baja_no_borra_el_equipo_ni_sus_eventos`); `TrabajoDelTecnico.test.tsx` |
| **RF-10** Registrar un servicio completo, con sus cambios de componentes o software | Admin | API: `Historial/`. App: abrir servicio y registrar cada etapa | `ServiciosTests`, `HistorialModeloTests`; `TrabajoDelTecnico.test.tsx`; punta a punta: `servicio-completo.e2e.js` |
| **RF-11** Adjuntar evidencia a un servicio | Admin | API: `Adjuntos/`. App: "Agregar evidencia" | `AdjuntosTests`, `NormalizadorArchivosTests`; `AltaYArchivos.test.tsx`; punta a punta |
| **RF-12** Guardar notas internas, precio y tiempo, invisibles para el cliente | Admin | API: `Historial/`, con filtro global. App: recuadro "Solo la ves tú" | `ParteInternaTests`, `RecorridoDeRutasTests` (recorre todas las rutas como cliente), `InformesTests`; `FichaEquipo.test.tsx` (centinelas); punta a punta |
| **RF-13** Corregir un registro dejando la versión anterior y el motivo | Admin | API: `Historial/` y los triggers de la base. App: "Corregir…" en la ficha y en la línea de vida | `CorreccionesTests`, `HistorialModeloTests` (`La_base_impide_reescribir_o_borrar_el_historial`); `Correcciones.test.tsx`, `diferencias.test.ts` |
| **RF-14** Ver el historial de un equipo en orden cronológico | Ambos | API: `GET /api/equipos/{id}/historial`. En la API y en el PDF, del más antiguo al más reciente. App: línea de vida en la ficha, con lo más reciente primero (`?orden=reciente`) | `ServiciosTests` (`El_historial_va_del_evento_mas_antiguo_al_mas_reciente_por_paginas`), `CriterioDeSalidaTests`; `FichaEquipo.test.tsx` |
| **RF-15** Ver los equipos de una empresa con su estado y la fecha del último servicio | Ambos | API: `GET /api/equipos` (`empresaId`, `ultimoServicio`). App: `/equipos`, separados por empresa y con "Ver solo esta empresa" | `AtencionTests`, `AislamientoTests`, `PaginacionTests`; `Equipos.test.tsx` |
| **RF-16** Buscar equipos por serial, nombre o usuario asignado | Admin | API: `GET /api/equipos?buscar=`. App: panel y `/equipos` | `BuscarEquiposTests`; `Equipos.test.tsx`, `Panel.test.tsx` |
| **RF-17** Exportar a PDF el historial de un equipo, sin campos internos | Ambos | API: `Informes/`. App: "Descargar historial en PDF" | `InformesTests`; `FichaEquipo.test.tsx` |
| **RF-18** Panel con los equipos pendientes de revisión y los que llevan más de seis meses sin servicio | Admin | API: `estado=pendiente`, `atencion=sin_servicio`. App: `/panel` | `AtencionTests`; `Panel.test.tsx` |
| **RF-19** Etiqueta QR imprimible que abre la hoja de vida según el rol | Ambos | API: `GET /api/equipos/{id}/etiqueta`. App: `/equipos/:codigo` | `EtiquetaTests`; `FichaEquipo.test.tsx`, `Entrar.test.tsx`; escaneada con un celular real el 2026-12-20 |
| **RF-20** Trasladar un equipo a otra empresa, que solo ve el diagnóstico del traslado y lo que pase después | Admin | API: `Inventario/` y los filtros de `Datos/`. App: "Trasladar el equipo" en la ficha | `TrasladosTests` (recorre todas las rutas como cliente de cada empresa), `EmpresaDelHistorialTests`; `Trasladar.test.tsx`; punta a punta: `servicio-completo.e2e.js` |
| **RF-21** Borrar los datos personales de quien lo pida, sin borrar el historial | Admin | API: `Privacidad/` y los triggers de `Supresiones`. App: `/administracion/borrados` | `SupresionesTests` (una marca única en cada lugar, que después se busca en todas las columnas de la base y en los registros), `RecorridoDeRutasTests`; `Borrados.test.tsx`; punta a punta: `borrado.e2e.js` |
| **RF-22** Demo con datos ficticios que se reinicia sola, separada de los datos reales | Visitante | API: `Demo/` y los triggers de `MarcaDemo`. App: `web/src/demo`. Guía: `docs/demo.md`. Lista y probada en local; se publica en la Fase 6 | `BarrerasDemoTests` (una por cada condición que impide borrar otra base), `DemoTests` (también que el QR de la entrada abra un equipo que ven los dos papeles); `Demo.test.tsx` |

**Nota sobre RNF-03** ("ningún registro se borra"): tiene una excepción, aprobada el 2026-12-26. Un dato personal dentro de un texto se reemplaza por
"[dato personal borrado]", y un archivo, por una imagen que lo dice. El registro, su fecha y su autor no cambian, y queda constancia.

## Lo que falta de RF-02

La recuperación por correo va en la Fase 6 (decisión del 2026-12-21; antes iba en la 8). Pide un servicio de correo, que se
elige al publicar. Mientras tanto, el cliente que olvida su contraseña le pide otro enlace al técnico. Si la olvida el
técnico, genera su enlace desde la base: [recuperar-el-acceso-del-tecnico.md](recuperar-el-acceso-del-tecnico.md).

## Huecos encontrados al escribir este documento

Los tres se completaron en `0.4.0`:

- **Listado por empresa (RF-15).** La API ya filtraba, pero la app mezclaba las empresas en una sola lista.
- **PDF de un equipo sin confirmar** (regla de negocio del mapa: mientras esté pendiente no aparece en el PDF). La API lo
  generaba; ahora responde 409 y la app no ofrece el botón. Prueba:
  `Un_equipo_sin_confirmar_no_tiene_pdf_y_uno_de_baja_lo_conserva`.
- **Pieza que pasa de un equipo a otro** (regla de negocio del mapa: queda en los dos historiales). Solo salía en el equipo
  del servicio y la app no preguntaba de dónde venía. Prueba:
  `Una_pieza_que_pasa_de_un_equipo_a_otro_queda_en_los_dos_historiales`.

## Requisitos no funcionales que cubre la Fase 4

| Requisito | Qué lo demuestra | Qué no está probado |
|---|---|---|
| Aislamiento entre empresas | `AislamientoTests`, `EmpresaDelHistorialTests`, `TrasladosTests`, `HistorialModeloTests` (`Toda_tabla_nueva_tiene_filtro_global`); punta a punta con un cliente de otra empresa | |
| Uso desde el celular | Áreas táctiles medidas en `accesibilidad.e2e.js`; prueba del dueño con un Motorola y Chrome | iPhone y Safari |
| Accesibilidad AA | `accesibilidad.e2e.js`: contraste, nombres, encabezados, teclado, foco y movimiento reducido en los dos temas, más las reglas A y AA de axe-core | Un lector de pantalla real: solo se revisan los nombres y los roles que leería |
| Borrador de los formularios | `TrabajoDelTecnico.test.tsx`, `AltaYArchivos.test.tsx` | |
| Nadie pisa el cambio de otro ni pierde lo escrito (Fase 5) | `PantallaViejaTests`, `PantallaVieja.test.tsx`; punta a punta con dos pestañas: `pantalla-vieja.e2e.js` | |
| Formularios por pasos: a la vista el título al avanzar y el punto de antes al volver, con el foco donde toca | `pasos.e2e.js`, los seis formularios en tamaño de celular y con teclado | |
