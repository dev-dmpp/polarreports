# Plan de PolarReports

Ver el plan completo en el gestor documental:
`~/dev/active/valida-gestor-documental/docs/plan-polarreports.md`.

Resumen de decisiones cerradas (2026-12-27):

| Decisión | Valor |
|---|---|
| Nombre | **PolarReports** |
| `PackageId` raíz | **PolarDev.Reports.Core** (verificado libre en nuget.org) |
| Licencia | **AGPL-3.0-only** |
| Alcance | librería embebible; sin servidor, base ni login propios |
| PDF | **PDFsharp 6.2.4 (MIT)** fijado a esa versión; verificado en el `.nupkg`: licencia MIT, sin verificación de licencia en runtime. La 6.5.x pasó a AGPL-3.0-only |
| Dependencia de PDFsharp | solo el paquete `Export`; `Core` y `Engine` no la necesitan |
| Feed | pendiente: GitHub Packages o nuget.org |
| Migración del gestor | sí, en la fase 4 (el gestor pasa a `PackageReference` y deja de tener el código) |

## Fases

| Fase | Qué | Cierre |
|---|---|---|
| 0 | estructura, build, test trivial | `dotnet build` y `dotnet test` verdes |
| 1 | mover `ReportDefinition` y `ReportCatalog` a Core — **hecho** | los 120 tests unitarios del gestor pasan sin cambios |
| 2 | `Engine` + `IReportSource` — **hecho** | `test-report-builder` 92 y `test-reports` 29 verdes |
| 3 | `Export`: CSV/PDF/HTML/JSON, PDFsharp 6.2.4, separado de `IResult` — **hecho** | PDF y CSV equivalents al gestor; HTML/JSON probados |
| 4 | `AspNetCore` + migración del gestor — **hecho** | suite del gestor en 86/0 |
| 5 | XLSX (ClosedXML 0.105.1, licencia verificada) — **hecho**; XML queda fuera por ahora (decisión del 2026-12-27) | XLSX con valores, formato y color; abierto y verificado con ClosedXML en prueba |
| 6 | sample sin base de datos y documentación — **hecho** | `dotnet run` genera csv/pdf/xlsx/html/json; catálogo de fuentes del host |
| 7 | `dotnet pack`, tag, feed — **hecho** (Trusted Publishing a nuget.org) | 5 paquetes alineados en 0.2.0, incluido el paquete principal `PolarDev.Reports` 0.2.0; catálogo por defecto del gestor movido fuera de Core |
