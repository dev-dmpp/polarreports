using PolarDev.Reports;

namespace PolarDev.Reports.Export;

/// <summary>
/// La representación intermedia de un informe listo para dibujar: título, cabeceras, filas con su formato y
/// reglas de color, membrete, bloques y datos de la institución. Cada renderizador la dibuja a su formato;
/// agregar XLSX no toca el motor ni los otros formatos.
/// </summary>
public sealed record ReportDocument(
    string Title,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<object?>> Rows,
    IReadOnlyList<string?>? ColumnFormats = null,
    IReadOnlyList<IReadOnlyList<ReportCellRule>?>? ColumnRules = null,
    ReportLetterhead? Letterhead = null,
    ReportBands? Bands = null,
    string? Institution = null,
    string? Actor = null,
    string? ReportKey = null);

/// <summary>Un archivo generado: contenido, tipo MIME y extensión. El host decide cómo enviarlo.</summary>
public sealed record ReportFile(byte[] Content, string ContentType, string FileExtension)
{
    /// <summary>Nombre sugerido para la descarga, con la clave del informe y la fecha.</summary>
    public string FileName { get; init; } = "";
}

/// <summary>Un renderizador: un formato de salida. El motor no sabe de PDF, CSV ni HTML.</summary>
public interface IReportRenderer
{
    string Format { get; }
    string ContentType { get; }
    string FileExtension { get; }
    byte[] Render(ReportDocument document);
}
