using PolarDev.Reports;

namespace PolarDev.Reports.Export;

/// <summary>CSV con BOM para Excel: sale el dato crudo, sin formato ni color, para poder sumarlo.</summary>
public sealed class CsvReportRenderer : IReportRenderer
{
    public string Format => "csv";
    public string ContentType => "text/csv; charset=utf-8";
    public string FileExtension => "csv";

    public byte[] Render(ReportDocument document)
    {
        var csv = ReportFormatting.ToCsv(document.Headers, document.Rows);
        return System.Text.Encoding.UTF8.GetPreamble()
            .Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray();
    }
}
