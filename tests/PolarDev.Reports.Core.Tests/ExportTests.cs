using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using PolarDev.Reports.Export;

namespace PolarDev.Reports.Core.Tests;

public sealed class ExportTests
{
    private static ReportDocument Doc() => new(
        "Documentos por tipo",
        ["Tipo", "Total"],
        [
            ["Oficio", 3],
            ["Resolución <urgente>", 2],
        ],
        ColumnFormats: [null, ReportColumnFormat.Integer],
        ColumnRules: [null, [new ReportCellRule("gt", 2, "danger")]]);

    [Fact]
    public void EscapeCsv_neutralizes_formulas_and_quotes()
    {
        Assert.Equal("'=1+1", ReportExport.EscapeCsv("=1+1"));
        Assert.Equal("\"a\"\"b\"", ReportExport.EscapeCsv("a\"b"));
        Assert.Equal("texto normal", ReportExport.EscapeCsv("texto normal"));
    }

    [Fact]
    public void Csv_renderer_has_bom_and_content_type()
    {
        var file = ReportExport.Render(Doc(), "csv");
        Assert.Equal("csv", file.FileExtension);
        Assert.StartsWith("text/csv", file.ContentType);
        Assert.Equal(0xEF, file.Content[0]);
        var text = Encoding.UTF8.GetString(file.Content).TrimStart('\uFEFF');
        Assert.Contains("Tipo,Total", text);
        Assert.Contains("Oficio,3", text);
    }

    [Fact]
    public void Json_renderer_emits_columns_and_rows()
    {
        var file = ReportExport.Render(Doc(), "json");
        Assert.Equal("application/json; charset=utf-8", file.ContentType);
        using var json = JsonDocument.Parse(file.Content);
        Assert.Equal("Documentos por tipo", json.RootElement.GetProperty("title").GetString());
        Assert.Equal(2, json.RootElement.GetProperty("rows").GetArrayLength());
    }

    [Fact]
    public void Html_renderer_escapes_and_marks_the_rule()
    {
        var file = ReportExport.Render(Doc(), "html");
        var html = Encoding.UTF8.GetString(file.Content);
        Assert.Contains("Documentos por tipo", html);
        Assert.Contains("Resolución &lt;urgente&gt;", html);
        Assert.Contains("cell-danger", html);
        Assert.DoesNotContain("<urgente>", html);
    }

    [Fact]
    public void Pdf_renderer_starts_with_pdf_header()
    {
        var file = ReportExport.Render(Doc(), "pdf");
        Assert.Equal("pdf", file.FileExtension);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(file.Content, 0, 5));
        Assert.True(file.Content.Length > 1000);
    }

    [Fact]
    public void Xlsx_renderer_keeps_values_and_rule_color()
    {
        var file = ReportExport.Render(Doc(), "xlsx");
        Assert.Equal("xlsx", file.FileExtension);
        using var stream = new MemoryStream(file.Content);
        using var workbook = new XLWorkbook(stream);
        var hoja = workbook.Worksheet(1);
        Assert.Equal("Documentos por tipo", hoja.Cell(1, 1).GetString());
        Assert.Equal("Tipo", hoja.Cell(3, 1).GetString());
        Assert.Equal("Oficio", hoja.Cell(4, 1).GetString());
        Assert.Equal(3, hoja.Cell(4, 2).GetValue<int>());
        Assert.Equal("Resolución <urgente>", hoja.Cell(5, 1).GetString());
        // La regla «mayor que 2 -> danger» se aplica como color de fuente.
        Assert.True(hoja.Cell(4, 2).Style.Font.Bold);
        Assert.Equal(ClosedXML.Excel.XLColor.FromArgb(178, 34, 34), hoja.Cell(4, 2).Style.Font.FontColor);
    }

    [Fact]
    public void Unknown_format_falls_back_to_csv()
    {
        var file = ReportExport.Render(Doc(), "formatos-inventados");
        Assert.Equal("csv", file.FileExtension);
    }
}
