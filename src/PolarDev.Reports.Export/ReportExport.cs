using PolarDev.Reports;

namespace PolarDev.Reports.Export;

/// <summary>
/// Fachada de exportación: aplica formatos y reglas, arma el <see cref="ReportDocument"/> y elige el
/// renderizador del formato pedido. No conoce HTTP, ASP.NET ni la configuración del host.
/// </summary>
public static class ReportExport
{
    public static readonly IReadOnlyDictionary<string, IReportRenderer> Renderers =
        new IReportRenderer[]
        {
            new CsvReportRenderer(),
            new PdfReportRenderer(),
            new HtmlReportRenderer(),
            new JsonReportRenderer(),
            new XlsxReportRenderer(),
        }.ToDictionary(r => r.Format, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<IReadOnlyList<object?>> Format(IReadOnlyList<string> columns,
        IEnumerable<IReadOnlyList<object?>> rows, IReadOnlyList<string?>? formats) =>
        ReportFormatting.Format(columns, rows, formats);

    public static IReadOnlyList<string?> Formats(ReportDefinition definition, IReadOnlyList<string> columns) =>
        ReportFormatting.Formats(definition, columns);

    public static IReadOnlyList<IReadOnlyList<ReportCellRule>?> Rules(ReportDefinition definition, IReadOnlyList<string> columns) =>
        ReportFormatting.Rules(definition, columns);

    public static object? Apply(object? valor, string? format) => ReportFormatting.Apply(valor, format);

    public static string ToCsv(IReadOnlyList<string> encabezados, IEnumerable<IReadOnlyList<object?>> filas) =>
        ReportFormatting.ToCsv(encabezados, filas);

    public static string EscapeCsv(object? valor) => ReportFormatting.EscapeCsv(valor);

    public static IReadOnlyList<string> Headers(ReportDefinition definition, IReadOnlyList<string> columns) =>
        ReportFormatting.Headers(definition, columns);

    public static byte[] ToPdf(string title, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<object?>> rows,
        string? institucion = null, IReadOnlyList<string?>? columnFormats = null,
        ReportLetterhead? letterhead = null, string? actor = null,
        IReadOnlyList<IReadOnlyList<ReportCellRule>?>? columnRules = null,
        ReportBands? bands = null) =>
        PdfReportRenderer.ToPdf(title, headers, rows, institucion, columnFormats, letterhead, actor, columnRules, bands);

    /// <summary>Renderiza a un archivo. Un formato desconocido cae a CSV, igual que hacía el exportador anterior.</summary>
    public static ReportFile Render(string report, string title, IReadOnlyList<string> headers,
        IEnumerable<IReadOnlyList<object?>> rows, string? format = null, string? institucion = null,
        IReadOnlyList<string?>? columnFormats = null, ReportLetterhead? letterhead = null,
        string? actor = null, IReadOnlyList<IReadOnlyList<ReportCellRule>?>? columnRules = null,
        ReportBands? bands = null)
    {
        var data = rows as IReadOnlyList<IReadOnlyList<object?>> ?? rows.ToList();
        var document = new ReportDocument(title, headers, data, columnFormats, columnRules, letterhead, bands,
            institucion, actor, report);
        return Render(document, format);
    }

    public static ReportFile Render(ReportDocument document, string? format = null)
    {
        var key = string.IsNullOrWhiteSpace(format) ? "csv" : format.Trim().ToLowerInvariant();
        if (!Renderers.TryGetValue(key, out var renderer)) renderer = Renderers["csv"];
        var bytes = renderer.Render(document);
        var stamp = DateTimeOffset.Now.ToString("yyyyMMdd-HHmm");
        var name = $"{document.ReportKey ?? "informe"}-{stamp}.{renderer.FileExtension}";
        return new ReportFile(bytes, renderer.ContentType, renderer.FileExtension) { FileName = name };
    }
}
