using ClosedXML.Excel;
using PolarDev.Reports;

namespace PolarDev.Reports.Export;

/// <summary>
/// XLSX con ClosedXML. La tabla conserva los valores crudos (números como números, fechas como fechas) y las
/// reglas de color se aplican en la celda: es el formato para cruzar el informe en una hoja de cálculo.
/// </summary>
public sealed class XlsxReportRenderer : IReportRenderer
{
    public string Format => "xlsx";
    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public string FileExtension => "xlsx";

    public byte[] Render(ReportDocument document)
    {
        using var workbook = new XLWorkbook();
        var hoja = workbook.Worksheets.Add("Informe");
        var columnas = Math.Max(1, document.Headers.Count);

        hoja.Cell(1, 1).Value = document.Title;
        hoja.Range(1, 1, 1, columnas).Merge();
        hoja.Cell(1, 1).Style.Font.Bold = true;
        hoja.Cell(1, 1).Style.Font.FontSize = 14;

        var filaCabecera = 3;
        for (var c = 0; c < document.Headers.Count; c++)
        {
            var celda = hoja.Cell(filaCabecera, c + 1);
            celda.Value = document.Headers[c];
            celda.Style.Font.Bold = true;
            celda.Style.Fill.BackgroundColor = XLColor.FromArgb(232, 237, 243);
            celda.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        }

        for (var i = 0; i < document.Rows.Count; i++)
        {
            var fila = document.Rows[i];
            var numeroFila = filaCabecera + 1 + i;
            for (var c = 0; c < document.Headers.Count; c++)
            {
                var crudo = c < fila.Count ? fila[c] : null;
                var celda = hoja.Cell(numeroFila, c + 1);
                AsignarValor(celda, crudo);
                var formato = document.ColumnFormats is not null && c < document.ColumnFormats.Count
                    ? document.ColumnFormats[c] : null;
                if (formato == ReportColumnFormat.Date) celda.Style.DateFormat.Format = "yyyy-mm-dd";
                else if (formato == ReportColumnFormat.DateTime) celda.Style.DateFormat.Format = "yyyy-mm-dd hh:mm";
                var tono = document.ColumnRules is not null && c < document.ColumnRules.Count
                    ? ReportCellRules.ToneFor(document.ColumnRules[c], crudo) : null;
                if (tono is not null)
                {
                    celda.Style.Font.FontColor = tono switch
                    {
                        "danger" => XLColor.FromArgb(178, 34, 34),
                        "warning" => XLColor.FromArgb(176, 108, 0),
                        _ => XLColor.FromArgb(21, 115, 71),
                    };
                    celda.Style.Font.Bold = true;
                }
            }
        }

        if (document.Headers.Count > 0) hoja.Columns(1, document.Headers.Count).AdjustToContents();
        using var salida = new MemoryStream();
        workbook.SaveAs(salida);
        return salida.ToArray();
    }

    private static void AsignarValor(IXLCell celda, object? valor)
    {
        switch (valor)
        {
            case null: return;
            case string s: celda.Value = s; return;
            case bool b: celda.Value = b; return;
            case int i: celda.Value = i; return;
            case long l: celda.Value = l; return;
            case decimal d: celda.Value = d; return;
            case double d: celda.Value = d; return;
            case float f: celda.Value = f; return;
            case DateTimeOffset d: celda.Value = d.UtcDateTime; return;
            case DateTime d: celda.Value = d; return;
            case DateOnly d: celda.Value = d.ToDateTime(TimeOnly.MinValue); return;
            default: celda.Value = valor.ToString() ?? ""; return;
        }
    }
}
