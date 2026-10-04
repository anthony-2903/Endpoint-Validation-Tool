# Corrección de Windows / KB y Windows Update — 1.6.1

4 de octubre de 2026. Cambios locales; se mantiene el baseline pendiente de aprobación de TI.

## Causa comprobada

En 1.6.0 Windows / KB retornaba NO EVALUADO antes de consultar QFE cuando faltaban
Edition o MinimumBuild. Eso omitía el inventario de KB, aunque los datos básicos de
Windows ya estuvieran disponibles en la identificación del equipo.

Windows Update sí completaba la búsqueda local, pero una caché sin pendientes recibía
NO EVALUADO porque no prueba vigencia del catálogo. La evidencia local más reciente
confirma exactamente ese caso: Online=False, 0 actualizaciones pendientes conocidas y
sin reinicio pendiente. No era una excepción de la API en esa consulta registrada.

## Comportamiento corregido

| Situación | Resultado y datos |
| --- | --- |
| Windows consultado sin estándar definido | ADVERTENCIA: aprobación pendiente de TI. Muestra edición, build, UBR y KB devueltas por QFE. |
| Windows contra estándar definido | OK o FALLA según edición, build/UBR y KB configuradas. |
| Consulta/inventario no disponible | NO EVALUADO con error y los datos básicos disponibles. |
| Windows Update local completado sin pendientes conocidos | ADVERTENCIA: consulta completada, vigencia del catálogo pendiente. Muestra pendientes, reinicio y fuente. |
| Búsqueda fallida, abortada o parcialmente correcta | NO EVALUADO; no se aprueba. |
| Pendientes/reinicio requeridos por el baseline | ADVERTENCIA; no se aprueba. |

Las advertencias siguen impidiendo APTO. No se inventaron estándares, no se aprobó el
estado actual del equipo como baseline y no se activaron consultas en línea por defecto.
NO EVALUADO identifica una consulta que no pudo completarse; ADVERTENCIA también cubre
una consulta completada cuya aprobación requiere datos o comprobaciones adicionales.

## Verificación

- 123 pruebas de regresión de escritorio aprobadas con datos simulados.
- 6 pruebas web aprobadas.
- EXE compilado y web exportada correctamente.
- Pruebas nuevas: inventario visible sin estándar, comparación de build/UBR/KB,
  inventario no disponible y advertencias que siguen impidiendo APTO.
- No se ejecutó un escaneo completo ni una búsqueda online desde las herramientas de desarrollo.
  La comprobación del caso reportado leyó la evidencia JSON ya generada por el usuario.

## Artefactos

- Versión del EXE y baseline: 1.6.1.
- SHA-256 del EXE: `43b73ea8db26195ba978f19fa03b6832264b7a07b8451905ad965819cf1d1e46`.
- ZIP: `APPTA-1.6.1-beb95bee0dfd-Windows.zip`.
- SHA-256 del ZIP: `beb95bee0dfdd91767c9e5a316aa138522b2c5cab6786011452782654ba5ef74`.
- Generados en website/public/downloads y website/out/downloads.
- Extraer los tres archivos juntos en una carpeta nueva y ejecutar ese EXE. No mezclar
  el nuevo EXE con Baseline.json de 1.6.0: el pin del baseline lo rechazará.

El paquete sigue sin firma y los estándares corporativos permanecen pendientes.
Los límites y pendientes de arquitectura están documentados en
[la revisión de 1.6.0](CORRECCIONES-SEGURIDAD-1.6.0.md), que conserva sus hashes históricos.
