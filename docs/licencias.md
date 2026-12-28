# Licencias de PolarReports y sus dependencias

Verificado en los `.nupkg` reales (2026-12-27), no en el README de cada proyecto.

| Paquete | Versión | Licencia | Nota |
|---|---|---|---|
| PolarReports (los paquetes) | 0.1.0 / `PolarDev.Reports` 0.1.1 | **AGPL-3.0-only** | decisión propia; `LICENSE` en la raíz y `PackageLicenseExpression` en `Directory.Build.props` |
| **PDFsharp** | **6.2.4** | **MIT** | fijado a 6.2.4; desde 6.5.0 pasó a AGPL-3.0-only |
| **ClosedXML** | 0.105.1 | **MIT** | XLSX |
| System.Security.Cryptography.Pkcs | 10.0.13 | MIT | fijado por encima del 8.0.1 que pide PDFsharp (aviso NU1903) |
| ClosedXML.Parser | 2.0.0 | MIT | transitiva de ClosedXML |
| DocumentFormat.OpenXml | 3.x | MIT | transitiva de ClosedXML |
| ExcelNumberFormat | 1.1+ | MIT | transitiva de ClosedXML |
| RBush.Signed | 4.0.0 | MIT | transitiva de ClosedXML |
| SixLabors.Fonts | 2.x | **Six Labors Split License 1.0** | transitiva de ClosedXML: Apache-2.0 si se consume en software open source o como dependencia transitiva. PolarReports es AGPL-3.0 (open source), así que aplica Apache-2.0 |

La regla que se sigue (learned en el gestor): mirar la versión que se va a usar y las transitivas, no el
`LICENSE` visible del README. La trampa de PDFsharp 6.5+ es el ejemplo.
