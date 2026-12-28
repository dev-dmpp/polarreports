# PolarDev.Reports.AspNetCore

Endpoints mínimos de **PolarReports** para ASP.NET Core:

- `GET /api/reports/catalog`, `/variables`, `/option-sources`, `/options/{source}`, `/choices`
- `GET/PUT/DELETE /api/reports/definitions...`
- `GET /api/reports/definitions/{key}/run` y `/export` (CSV, PDF, HTML, JSON)
- `POST /api/reports/preview`

El host registra `IReportStore`, `ReportRunner` (con sus `IReportSource`) y llama:

```csharp
app.MapReportEndpoints(new ReportEndpointOptions
{
    AuthorizeRead = b => b.RequireAuthorization("work", "view-all"),
    AuthorizeWrite = b => b.RequireAuthorization("work", "admin"),
    AuthorizeRun = b => b.RequireAuthorization(),
    SourceDenied = async (ctx, source, ct) => ...,
    InstitutionAsync = async (ctx, ct) => ...,
    OptionValues = async (ctx, source, ct) => ...,
});
```

No impone políticas, capacidades ni catálogo: eso lo decide el host.
