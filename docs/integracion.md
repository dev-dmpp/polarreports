# Integrar PolarReports en un proyecto .NET

## 1. Referenciar los paquetes

```xml
<!-- Consola, worker o biblioteca: un solo paquete principal -->
<PackageReference Include="PolarDev.Reports" Version="0.2.0" />

<!-- O en una app ASP.NET Core: trae Core + Engine + Export + endpoints -->
<PackageReference Include="PolarDev.Reports.AspNetCore" Version="0.2.0" />
```

Las piezas sueltas (`Core`, `Engine`, `Export`) siguen disponibles si querés referenciar solo una.

`Core` y `Engine` no dependen de EF Core ni de ASP.NET. `Export` es el único que trae PDFsharp y ClosedXML;
un host que solo quiera JSON/CSV puede no referenciarlo (o referenciar solo `Core` + `Engine` si no va a
exportar).

## 2. Declarar una fuente (`IReportSource`)

La fuente es el contrato entre el host y el motor. Devuelve filas ya agrupadas y agregadas; el motor aplica
orden, tope, columnas calculadas y resultado.

```csharp
public sealed class VentasSource : IReportSource
{
    public ReportSource Source { get; } = new("ventas", "Ventas",
    [
        new ReportField("sucursal", "Sucursal", ReportFieldKind.Text),
        new ReportField("ingresos", "Ingresos", ReportFieldKind.Number),
        new ReportField("egresos", "Egresos", ReportFieldKind.Number),
    ]);

    public Task<IReadOnlyList<Dictionary<string, object?>>> QueryAsync(
        ReportDefinition definition, CancellationToken ct)
    {
        // Consulta tu base/API usando definition.Query.Filter (ya resueltos los parámetros) y
        // definition.Query.GroupBy + Aggregate. Devolvé una fila por grupo con las claves de GroupBy y As.
    }
}
```

El catálogo de fuentes es el de tus `ReportSource`: la definición se valida contra **esas** fuentes, no hay
catálogo global fijo. Para agregar una fuente nueva se agrega un `ReportSource` y su implementación.

## 3. Crear el ejecutor

```csharp
var runner = new ReportRunner([new VentasSource()]);
var contexto = new ReportRunContext(
    new Dictionary<string, string?> { ["sucursal"] = "Centro" },
    actor: "operador", institucion: "Institución", DateOnly.FromDateTime(DateTime.UtcNow));

var (resultado, errores) = await runner.RunAsync(definicion, ct, contexto);
```

Sin contexto se usan los defectos de los parámetros. `ReportRunner` acepta un segundo argumento `catalog`
solo si querés validar definiciones sin registrar el ejecutor.

## 4. Exportar

```csharp
var headers = ReportExport.Headers(definicion, resultado.Columns);
var rows = resultado.Rows
    .Select(r => (IReadOnlyList<object?>)resultado.Columns.Select(c => (object?)r.GetValueOrDefault(c)).ToList())
    .ToList();

var archivo = ReportExport.Render("ventas-por-sucursal", definicion.Name, headers, rows, "pdf",
    institucion: "Institución", columnFormats: ReportExport.Formats(definicion, resultado.Columns),
    letterhead: definicion.View.Letterhead, actor: "operador",
    columnRules: ReportExport.Rules(definicion, resultado.Columns), bands: definicion.View.Bands);

await File.WriteAllBytesAsync("ventas.pdf", archivo.Content);
```

Formatos: `csv`, `pdf`, `xlsx`, `html`, `json`. Cada uno es un `IReportRenderer`; el host recibe un
`ReportFile` (contenido, MIME, extensión, nombre) y decide cómo enviarlo. Un formato desconocido cae a CSV.

## 5. Opcional: endpoints ASP.NET Core

```csharp
builder.Services.AddSingleton<IReportStore, MiReportStore>();
builder.Services.AddScoped<ReportRunner>(sp => new ReportRunner([new VentasSource()]));

app.MapReportEndpoints(new ReportEndpointOptions
{
    AuthorizeRead = b => b.RequireAuthorization("reports.read"),
    AuthorizeWrite = b => b.RequireAuthorization("reports.admin"),
    AuthorizeRun = b => b.RequireAuthorization(),
    Catalog = ventasSource.Sources, // las fuentes que expone /catalog
    SourceDenied = async (ctx, source, ct) => ...,      // autorización por fuente
    InstitutionAsync = async (ctx, ct) => ...,         // membrete
    OptionValues = async (ctx, source, ct) => ...,      // orígenes de lista propios
});
```

Las políticas, capacidades, almacén y ajustes son del host. El paquete no impone ninguno.

## 6. Sample ejecutable

```bash
dotnet run --project samples/PolarReports.Sample -- /tmp/polarreports-sample
```

Genera `ventas-por-sucursal.{csv,pdf,xlsx,html,json}` sin base de datos: fuente en memoria, parámetro de lista,
columna calculada, formato y color condicional, membrete y firma.

## Licencias

Ver `docs/licencias.md`. PolarReports es **AGPL-3.0-only**: si se usa en un servicio por red, el host debe
ofrecer su código a los usuarios.
