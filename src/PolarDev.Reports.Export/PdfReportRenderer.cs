using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PolarDev.Reports;
using static PolarDev.Reports.Export.ReportFormatting;

namespace PolarDev.Reports.Export;

/// <summary>Renderizador PDF: PDFsharp 6.2.4 (MIT), tabloide apaisado, con membrete, formato y color.</summary>
public sealed class PdfReportRenderer : IReportRenderer
{
    public string Format => "pdf";
    public string ContentType => "application/pdf";
    public string FileExtension => "pdf";

    public byte[] Render(ReportDocument document) =>
        ToPdf(document.Title, document.Headers, document.Rows, document.Institution, document.ColumnFormats,
            document.Letterhead, document.Actor, document.ColumnRules, document.Bands);

    public static byte[] ToPdf(string title, IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<object?>> rows,
        string? institucion = null, IReadOnlyList<string?>? columnFormats = null,
        ReportLetterhead? letterhead = null, string? actor = null,
        IReadOnlyList<IReadOnlyList<ReportCellRule>?>? columnRules = null,
        ReportBands? bands = null)
    {
        // Los huecos del membrete y del pie se resuelven con el mismo mecanismo que un filtro, y con las mismas
        // variables del sistema: no hay una segunda sintaxis de plantilla en el producto.
        var contexto = new ReportRunContext(
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase), actor, institucion,
            DateOnly.FromDateTime(DateTime.UtcNow));
        var encabezado = string.IsNullOrWhiteSpace(letterhead?.Header) ? null : contexto.Resolve(letterhead!.Header).Trim();
        var pie = string.IsNullOrWhiteSpace(letterhead?.Footer) ? null : contexto.Resolve(letterhead!.Footer).Trim();
        // Los bloques usan el MISMO mecanismo de huecos que el membrete y los filtros.
        var resumen = string.IsNullOrWhiteSpace(bands?.Summary) ? null : contexto.Resolve(bands!.Summary).Trim();
        var firma = string.IsNullOrWhiteSpace(bands?.Signature) ? null : contexto.Resolve(bands!.Signature).Trim();
        // Las reglas de color se evalúan sobre el valor CRUDO (antes del formato): «mayor que 100» es una
        // comparación numérica, y un valor formateado con separadores de miles no compara.
        var originales = rows as IReadOnlyList<IReadOnlyList<object?>> ?? rows.ToList();
        // El PDF es el papel que se lee y se firma: acá sí se aplica el formato declarado de cada columna.
        rows = Format(headers, originales, columnFormats);
        var tipografia = ReportTypography.Tipografia();
        if (tipografia is null)
            throw new InvalidOperationException("No hay tipografía disponible para generar el PDF del informe.");
        var face = tipografia.DefaultFontName;
        const double pageWidth = 842, pageHeight = 595, margin = 28, rowHeight = 16, headerHeight = 22;
        var fontTitle = new XFont(face, 14, XFontStyleEx.Bold);
        var fontHead = new XFont(face, 8, XFontStyleEx.Bold);
        var fontBody = new XFont(face, 8, XFontStyleEx.Regular);
        var fontFoot = new XFont(face, 7, XFontStyleEx.Regular);
        var headerBrush = new XSolidBrush(XColor.FromArgb(232, 237, 243));
        // Los tres tonos, en la misma paleta que la interfaz. No se elige color libre: tres alcanzan para
        // avisar, y un selector de color obliga a explicar contraste y accesibilidad.
        var Tonos = new Dictionary<string, XBrush>
        {
            ["danger"] = new XSolidBrush(XColor.FromArgb(178, 34, 34)),
            ["warning"] = new XSolidBrush(XColor.FromArgb(176, 108, 0)),
            ["ok"] = new XSolidBrush(XColor.FromArgb(21, 115, 71)),
        };
        var linePen = new XPen(XColor.FromArgb(190, 198, 208), 0.4);
        var gray = new XSolidBrush(XColor.FromArgb(90, 100, 115));
        var disponibles = pageWidth - margin * 2;
        var columnas = Math.Max(1, headers.Count);
        var pesos = new double[columnas];
        for (var c = 0; c < columnas; c++)
        {
            var max = headers[c].Length;
            foreach (var fila in rows) max = Math.Max(max, Formato(fila.Count > c ? fila[c] : null).Length);
            pesos[c] = Math.Clamp(max, 5, 40);
        }
        var suma = pesos.Sum();
        var anchos = pesos.Select(p => disponibles * p / suma).ToArray();

        // El logo se carga UNA vez y se reusa en cada página: abrir el archivo por página sería trabajo
        // repetido en un informe de cien páginas. Si no se puede leer, el informe sale igual sin logo -- un
        // membrete roto no puede impedir que se genere el informe.
        XImage? logo = null;
        if (!string.IsNullOrWhiteSpace(letterhead?.LogoPath))
        {
            try { logo = XImage.FromFile(letterhead!.LogoPath!); } catch { logo = null; }
        }
        using var document = new PdfDocument();
        document.Info.Title = title;
        if (!string.IsNullOrWhiteSpace(institucion)) document.Info.Author = institucion;
        var graphics = (XGraphics?)null;
        var pageNumber = 0;
        var y = 0.0;
        void Footer()
        {
            if (graphics is null) return;
            graphics.DrawString(pie ?? $"{title} · generado {DateTimeOffset.Now:yyyy-MM-dd HH:mm}",
                fontFoot, gray, new XRect(margin, pageHeight - 20, disponibles - 40, 12), XStringFormats.TopLeft);
            graphics.DrawString($"Página {pageNumber}", fontFoot, gray,
                new XRect(pageWidth - margin - 90, pageHeight - 20, 90, 12), XStringFormats.TopRight);
        }
        void BeginPage()
        {
            Footer();
            graphics?.Dispose();
            var page = document.AddPage();
            page.Width = XUnit.FromPoint(pageWidth);
            page.Height = XUnit.FromPoint(pageHeight);
            graphics = XGraphics.FromPdfPage(page);
            pageNumber++;
            // Membrete: la institución arriba y el título del informe debajo, como en un oficio. Sin nombre
            // configurado no se deja un hueco: el título ocupa el mismo lugar de siempre.
            var conMembrete = !string.IsNullOrWhiteSpace(institucion);
            if (conMembrete)
                graphics.DrawString(institucion, fontFoot, gray,
                    new XRect(margin, margin - 4, disponibles, 12), XStringFormats.TopLeft);
            var lineaTitulo = margin - 2;
            if (conMembrete) lineaTitulo = margin + 10;
            graphics.DrawString(title, fontTitle, XBrushes.Black,
                new XRect(margin, lineaTitulo, disponibles, 20), XStringFormats.TopLeft);
            // La línea propia del membrete va DEBAJO del título: es el «Dirección de Archivo» que acompaña al
            // nombre de la institución, no un subtítulo del informe.
            var extra = 0.0;
            if (encabezado is not null)
            {
                graphics.DrawString(encabezado, fontFoot, gray,
                    new XRect(margin, lineaTitulo + 18, disponibles, 12), XStringFormats.TopLeft);
                extra = 12;
            }
            if (logo is not null)
            {
                // El logo va arriba a la derecha, a la altura del membrete, sin tapar el título (que ocupa el
                // ancho disponible): se reserva su columna y se dibuja escalado a 22 pt de alto.
                var alto = 22.0;
                var ancho = logo.PixelWidth * (alto / Math.Max(1, logo.PixelHeight));
                graphics.DrawImage(logo, pageWidth - margin - ancho, margin - 6, ancho, alto);
            }
            y = (conMembrete ? margin + 36 : margin + 24) + extra;
            // Resumen: solo en la PRIMERA página, antes de la cabecera de la tabla. Se dibuja con salto de
            // línea por ancho, así un texto largo no se sale del papel ni pisa la tabla.
            if (resumen is not null && pageNumber == 1)
            {
                foreach (var linea in Envolver(graphics, resumen, fontBody, disponibles))
                {
                    graphics.DrawString(linea, fontBody, XBrushes.Black,
                        new XRect(margin, y, disponibles, 12), XStringFormats.TopLeft);
                    y += 13;
                }
                y += 6;
            }
            graphics.DrawRectangle(headerBrush, margin, y, disponibles, headerHeight);
            var x = margin;
            for (var c = 0; c < columnas; c++)
            {
                graphics.DrawString(Recortar(graphics, headers[c], fontHead, anchos[c] - 8), fontHead, XBrushes.Black,
                    new XRect(x + 4, y + 4, anchos[c] - 8, headerHeight), XStringFormats.TopLeft);
                x += anchos[c];
            }
            y += headerHeight;
            graphics.DrawLine(linePen, margin, y, margin + disponibles, y);
        }
        BeginPage();
        var filaIndex = 0;
        foreach (var fila in rows)
        {
            filaIndex++;
            if (y + rowHeight > pageHeight - margin - 18) BeginPage();
            var x = margin;
            for (var c = 0; c < columnas; c++)
            {
                var texto = Formato(fila.Count > c ? fila[c] : null);
                // El tono sale del valor CRUDO de la misma fila; si no hay regla, negro como siempre.
                var crudo = filaIndex < originales.Count && originales[filaIndex].Count > c ? originales[filaIndex][c] : null;
                var tono = columnRules is not null && c < columnRules.Count
                    ? ReportCellRules.ToneFor(columnRules[c], crudo) : null;
                graphics!.DrawString(Recortar(graphics, texto, fontBody, anchos[c] - 8), fontBody,
                    // `tono` es null cuando ninguna regla aplica: indexar el diccionario con null lanza.
                    (tono is not null ? Tonos.GetValueOrDefault(tono) : null) ?? XBrushes.Black,
                    new XRect(x + 4, y + 2, anchos[c] - 8, rowHeight), XStringFormats.TopLeft);
                x += anchos[c];
            }
            y += rowHeight;
            graphics!.DrawLine(linePen, margin, y, margin + disponibles, y);
        }
        // Firma: al final de la ÚLTIMA página, después de la tabla. Si no cabe, se abre una página nueva para
        // no partir las líneas de firma a la mitad (un acta con la firma cortada no sirve).
        if (firma is not null && graphics is not null)
        {
            var lineasFirma = Envolver(graphics, firma, fontBody, disponibles);
            var alto = lineasFirma.Count * 14 + 24;
            if (y + alto > pageHeight - margin - 18) BeginPage();
            y += 18;
            foreach (var linea in lineasFirma)
            {
                graphics.DrawString(linea, fontBody, XBrushes.Black,
                    new XRect(margin, y, disponibles, 12), XStringFormats.TopLeft);
                y += 14;
            }
        }
        Footer();
        graphics?.Dispose();
        logo?.Dispose();
        using var output = new MemoryStream();
        document.Save(output, false);
        return output.ToArray();
    }

    private static string Formato(object? valor) => valor switch
    {
        null => "—",
        DateTimeOffset d => d.ToString("yyyy-MM-dd HH:mm:ss"),
        DateOnly d => d.ToString("yyyy-MM-dd"),
        bool b => b ? "si" : "no",
        IFormattable f when valor is not string => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
        _ => valor.ToString() ?? string.Empty,
    };

    /// <summary>
    /// Parte un texto en líneas que entran en el ancho dado, respetando los saltos de línea que ya trae.
    /// Se usa para el resumen y la firma: sin esto, un texto largo se sale del papel en silencio.
    /// </summary>
    private static IReadOnlyList<string> Envolver(XGraphics graphics, string texto, XFont font, double ancho)
    {
        var salida = new List<string>();
        foreach (var parrafo in texto.Replace("\r\n", "\n").Split('\n'))
        {
            if (parrafo.Length == 0) { salida.Add(""); continue; }
            var actual = "";
            foreach (var palabra in parrafo.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var prueba = actual.Length == 0 ? palabra : actual + " " + palabra;
                if (graphics.MeasureString(prueba, font).Width <= ancho) { actual = prueba; continue; }
                if (actual.Length > 0) salida.Add(actual);
                actual = palabra;
            }
            if (actual.Length > 0) salida.Add(actual);
        }
        return salida;
    }

    private static string Recortar(XGraphics graphics, string texto, XFont font, double ancho)
    {
        if (ancho <= 0 || graphics.MeasureString(texto, font).Width <= ancho) return texto;
        var bajo = 0; var alto = texto.Length;
        while (bajo < alto)
        {
            var medio = (bajo + alto + 1) / 2;
            if (graphics.MeasureString(texto[..medio] + "…", font).Width <= ancho) bajo = medio; else alto = medio - 1;
        }
        return bajo <= 0 ? "…" : texto[..bajo] + "…";
    }

}
