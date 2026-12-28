# PolarReports

Motor de reportería **embebible** para .NET: un host declara fuentes de datos y define informes; PolarReports
los valida, los ejecuta y los exporta. Sin JVM, sin `.jrxml`, sin servidor propio.

**Licencia:** AGPL-3.0-only. Si se usa en un servicio accesible por red, el host debe ofrecer su código a los
usuarios (sección 13 de la licencia). Ver `LICENSE`.

## Qué es y qué no

| Es | No es |
|---|---|
| Una librería que se referencia con `PackageReference` | Un servidor con base y login propios |
| Un catálogo cerrado de fuentes y campos: no hay SQL ni código en las definiciones | Un editor de SQL |
| Definiciones versionadas y publicadas, con parámetros, listas, formato condicional y columnas calculadas | Un `.jrxml` con bandas, expresiones libres y subinformes |
| Exportación a CSV, PDF, HTML, JSON (XLSX/XML después), cada formato en su renderizador | Una dependencia pesada que arrastra todo |

## Paquetes (plan)

| Paquete | Qué trae | Depende de |
|---|---|---|
| `PolarDev.Reports` | paquete principal para consola/worker: Core + Engine + Export | Core, Engine, Export |
| `PolarDev.Reports.Core` | definición, catálogo, validación, expresiones, contratos | nada |
| `PolarDev.Reports.Engine` | ejecución: definición → resultado | Core |
| `PolarDev.Reports.Export` | CSV, PDF, HTML, XLSX, JSON, XML | Core |
| `PolarDev.Reports.AspNetCore` | endpoints y descarga | Engine + Export |

La persistencia **no** es un paquete: el host implementa `IReportStore` contra su propia base.

## Estado

**Fase 6**: sample de consola (`samples/PolarReports.Sample`) y guía de integración (`docs/integracion.md`); XLSX con ClosedXML 0.105.1; XML queda para después. PDFsharp se usa **6.2.4, licencia MIT**, solo en el paquete `Export`.

## Publicación

Publicados en nuget.org como `PolarDev.Reports` (principal, 0.1.1), `.Core`, `.Engine`, `.Export` y `.AspNetCore` (0.1.0) mediante Trusted Publishing. Reintentar/actualizar: `v*` tag o `workflow_dispatch` en `.github/workflows/publish.yml`; pasos en [`docs/publicacion.md`](docs/publicacion.md).

## Comandos

```bash
dotnet build
dotnet test
dotnet run --project samples/PolarReports.Sample
```
