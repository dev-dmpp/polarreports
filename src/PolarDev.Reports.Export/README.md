# PolarDev.Reports.Export

Renderizadores de salida de **PolarReports**, uno por formato:

| Formato | Renderizador | Dependencia |
|---|---|---|
| `csv` | `CsvReportRenderer` | ninguna |
| `pdf` | `PdfReportRenderer` | PDFsharp **6.2.4 (MIT)** |
| `html` | `HtmlReportRenderer` | ninguna |
| `json` | `JsonReportRenderer` | ninguna |

El host pide `ReportExport.Render(...)` y recibe un `ReportFile` (contenido, tipo MIME, extensión y nombre). No hay
dependencia de ASP.NET: el host decide cómo enviarlo. Agregar un formato es un renderizador más; los demás no se tocan.
