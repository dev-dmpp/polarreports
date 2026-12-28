# PolarDev.Reports.Engine

Ejecución de **PolarReports**: valida la definición, resuelve parámetros y huecos, pide las filas al
`IReportSource` del host, aplica orden, tope y columnas calculadas, y devuelve un `ReportResult`.

No depende de EF Core ni de ASP.NET. El host implementa `IReportSource` y lo registra.

## Uso mínimo

```csharp
var runner = new ReportRunner([new MiFuente()]);   // el host implementa IReportSource
var (result, errors) = await runner.RunAsync(definition, ct, context);
```

El motor aplica parámetros, orden, tope y columnas calculadas; el `QueryAsync` de la fuente devuelve las filas
agrupadas. No conoce EF Core ni ASP.NET.
