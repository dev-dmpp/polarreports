using System.Text.Json;
using PolarDev.Reports;

namespace PolarDev.Reports.Export;

/// <summary>JSON tabular: columnas declaradas y filas con su valor crudo. Es el formato para integrar con otro sistema.</summary>
public sealed class JsonReportRenderer : IReportRenderer
{
    public string Format => "json";
    public string ContentType => "application/json; charset=utf-8";
    public string FileExtension => "json";

    public byte[] Render(ReportDocument document)
    {
        var payload = new
        {
            title = document.Title,
            columns = document.Headers,
            rows = document.Rows.Select(row => row.ToArray()).ToArray(),
            total = document.Rows.Count,
        };
        return JsonSerializer.SerializeToUtf8Bytes(payload, new JsonSerializerOptions { WriteIndented = true });
    }
}
