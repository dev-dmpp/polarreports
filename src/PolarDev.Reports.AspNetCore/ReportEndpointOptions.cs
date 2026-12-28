using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PolarDev.Reports.Engine;

namespace PolarDev.Reports.AspNetCore;

/// <summary>
/// Lo que el host decide sobre los endpoints: políticas, autorización por fuente y datos de su instalación.
/// El paquete no conoce capacidades, políticas ni ajustes propios.
/// </summary>
public sealed class ReportEndpointOptions
{
    /// <summary>Cómo autorizar catálogo y lectura de definiciones. Por defecto, solo autenticado.</summary>
    public Func<RouteHandlerBuilder, RouteHandlerBuilder>? AuthorizeRead { get; set; }

    /// <summary>Cómo autorizar guardar y borrar definiciones. Por defecto, solo autenticado.</summary>
    public Func<RouteHandlerBuilder, RouteHandlerBuilder>? AuthorizeWrite { get; set; }

    /// <summary>Cómo autorizar ejecutar, exportar y previsualizar. Por defecto, solo autenticado.</summary>
    public Func<RouteHandlerBuilder, RouteHandlerBuilder>? AuthorizeRun { get; set; }

    /// <summary>Devuelve un 403 si el usuario no puede leer la fuente del informe; null si puede.</summary>
    public Func<HttpContext, string, CancellationToken, Task<IResult?>>? SourceDenied { get; set; }

    /// <summary>Las fuentes que el constructor expone en `/api/reports/catalog`. Si null, vacío.</summary>
    public IReadOnlyList<ReportSource>? Catalog { get; set; }

    /// <summary>Los orígenes de lista que expone el constructor (por ejemplo tipos documentales del host).</summary>
    public IReadOnlyList<ReportOptionSource>? OptionSources { get; set; }

    /// <summary>El nombre de la institución para el membrete del PDF, resuelto del host.</summary>
    public Func<HttpContext, CancellationToken, Task<string?>>? InstitutionAsync { get; set; }

    /// <summary>Valores de los orígenes de lista propios del host (por ejemplo «documentTypes»); null si no existe.</summary>
    public Func<HttpContext, string, CancellationToken, Task<IReadOnlyList<string>?>>? OptionValues { get; set; }
}
