using PolarDev.Reports;

namespace PolarDev.Reports.Export;

/// <summary>HTML imprimible: la tabla con su formato y color, membrete y bloques. No necesita PDFsharp.</summary>
public sealed class HtmlReportRenderer : IReportRenderer
{
    public string Format => "html";
    public string ContentType => "text/html; charset=utf-8";
    public string FileExtension => "html";

    public byte[] Render(ReportDocument document)
    {
        // Se aplica el formato declarado igual que en el PDF: la pantalla y el PDF tienen que decir lo mismo.
        var filas = ReportFormatting.Format(document.Headers, document.Rows, document.ColumnFormats);
        string enc(string? texto) => Html(texto);
        var sb = new System.Text.StringBuilder();
        sb.Append("<!doctype html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>").Append(enc(document.Title)).Append("</title>")
          .Append("<style>body{margin:0;padding:36px;background:#fff;color:#1f2430;font:14px/1.5 system-ui,sans-serif}")
          .Append("main{max-width:1100px;margin:auto}h1{font-size:22px;margin:4px 0}")
          .Append(".lead{color:#5b6470;margin:0 0 16px}table{border-collapse:collapse;width:100%;margin-top:14px}")
          .Append("th,td{border:1px solid #dfe4ea;padding:7px 9px;text-align:left;vertical-align:top}th{background:#eef1f5}")
          .Append(".cell-danger{color:#b14343;font-weight:600}.cell-warning{color:#95621c;font-weight:600}")
          .Append(".cell-ok{color:#2a8f64;font-weight:600}.block{margin:16px 0;white-space:pre-wrap}")
          .Append("@media print{body{padding:0}}</style></head><body><main>");
        if (!string.IsNullOrWhiteSpace(document.Institution))
            sb.Append("<div class=\"lead\">").Append(enc(document.Institution)).Append("</div>");
        sb.Append("<h1>").Append(enc(document.Title)).Append("</h1>");
        var ctx = new ReportRunContext(new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase),
            document.Actor, document.Institution, DateOnly.FromDateTime(DateTime.UtcNow));
        if (!string.IsNullOrWhiteSpace(document.Letterhead?.Header))
            sb.Append("<p class=\"lead\">").Append(enc(ctx.Resolve(document.Letterhead.Header))).Append("</p>");
        if (!string.IsNullOrWhiteSpace(document.Bands?.Summary))
            sb.Append("<div class=\"block\">").Append(enc(ctx.Resolve(document.Bands.Summary))).Append("</div>");
        sb.Append("<table><thead><tr>");
        foreach (var h in document.Headers) sb.Append("<th>").Append(enc(h)).Append("</th>");
        sb.Append("</tr></thead><tbody>");
        for (var i = 0; i < filas.Count; i++)
        {
            sb.Append("<tr>");
            for (var c = 0; c < document.Headers.Count; c++)
            {
                var crudo = i < document.Rows.Count && document.Rows[i].Count > c ? document.Rows[i][c] : null;
                var tono = document.ColumnRules is not null && c < document.ColumnRules.Count
                    ? ReportCellRules.ToneFor(document.ColumnRules[c], crudo) : null;
                sb.Append(tono is null ? "<td>" : $"<td class=\"cell-{tono}\">")
                  .Append(enc(filas[i].Count > c ? ReportFormatting.FormatValue(filas[i][c]) : ""))
                  .Append("</td>");
            }
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table>");
        if (!string.IsNullOrWhiteSpace(document.Bands?.Signature))
            sb.Append("<div class=\"block\">").Append(enc(ctx.Resolve(document.Bands.Signature))).Append("</div>");
        sb.Append("</main></body></html>");
        return System.Text.Encoding.UTF8.GetBytes(sb.ToString());
    }

    // HTML encoding mínimo y explícito: escapa los cinco caracteres peligrosos y deja UTF-8 legible (los
    // acentos no se convierten en entidades numéricas como hace WebUtility.HtmlEncode).
    private static string Html(string? texto) => (texto ?? "")
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&#39;");
}
