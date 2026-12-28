using System.Globalization;
using PolarDev.Reports;

namespace PolarDev.Reports.Export;

/// <summary>
/// Formato de presentación (fechas, números, etiquetas de columna y reglas de color) compartido por todos los
/// renderizadores. El CSV no aplica formato: es dato para cruzar en una hoja de cálculo.
/// </summary>
public static class ReportFormatting
{
    public static IReadOnlyList<IReadOnlyList<object?>> Format(IReadOnlyList<string> columns,
        IEnumerable<IReadOnlyList<object?>> rows, IReadOnlyList<string?>? formats)
    {
        if (formats is null || formats.All(string.IsNullOrEmpty)) return rows as IReadOnlyList<IReadOnlyList<object?>> ?? rows.ToList();
        var salida = new List<IReadOnlyList<object?>>();
        foreach (var fila in rows)
        {
            var nueva = new object?[fila.Count];
            for (var i = 0; i < fila.Count; i++)
                nueva[i] = i < formats.Count ? Apply(fila[i], formats[i]) : fila[i];
            salida.Add(nueva);
        }
        return salida;
    }

    /// <summary>El formato de cada columna, en el orden de `columns`, tal como lo declaró la vista.</summary>
    public static IReadOnlyList<string?> Formats(ReportDefinition definition, IReadOnlyList<string> columns)
    {
        var porClave = (definition.View?.Columns ?? []).Where(c => c?.Key is not null)
            .GroupBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Format, StringComparer.OrdinalIgnoreCase);
        return columns.Select(c => porClave.TryGetValue(c, out var f) ? f : null).ToList();
    }

    /// <summary>Las reglas de color de cada columna, en el orden de `columns`. Vacío si la vista no declara ninguna.</summary>
    public static IReadOnlyList<IReadOnlyList<ReportCellRule>?> Rules(ReportDefinition definition, IReadOnlyList<string> columns)
    {
        var porClave = (definition.View?.Columns ?? []).Where(c => c?.Key is not null)
            .GroupBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Rules, StringComparer.OrdinalIgnoreCase);
        return columns.Select(c => porClave.TryGetValue(c, out var r) ? r : null).ToList();
    }

    /// <summary>Un valor con su formato de presentación. Lo que no es número ni fecha sale tal cual.</summary>
    public static object? Apply(object? valor, string? format)
    {
        if (valor is null || string.IsNullOrEmpty(format)) return valor;
        var es = System.Globalization.CultureInfo.GetCultureInfo("es-PA");
        return format.ToLowerInvariant() switch
        {
            ReportColumnFormat.Date => valor switch
            {
                DateTimeOffset d => d.ToString("yyyy-MM-dd", es),
                DateOnly d => d.ToString("yyyy-MM-dd", es),
                DateTime d => d.ToString("yyyy-MM-dd", es),
                _ => valor,
            },
            ReportColumnFormat.DateTime => valor switch
            {
                DateTimeOffset d => d.ToString("yyyy-MM-dd HH:mm", es),
                DateOnly d => d.ToString("yyyy-MM-dd", es),
                DateTime d => d.ToString("yyyy-MM-dd HH:mm", es),
                _ => valor,
            },
            ReportColumnFormat.Number => ComoDecimal(valor) is { } n ? n.ToString("N1", es) : valor,
            // Redondeo normal (medio hacia arriba), no el bancario que hace `Math.Round` por defecto: en un
            // informe, 1.234,5 se lee como 1.235, y el bancario daría 1.234 sin que nadie entienda por qué.
            ReportColumnFormat.Integer => ComoDecimal(valor) is { } n
                ? Math.Round(n, MidpointRounding.AwayFromZero).ToString("N0", es) : valor,
            // El porcentaje del constructor es una FRACCIÓN del total cuando la columna ya es un número: se
            // muestra tal cual con el signo, sin inventar el denominador.
            ReportColumnFormat.Percent => ComoDecimal(valor) is { } n ? n.ToString("N1", es) + " %" : valor,
            _ => valor,
        };
    }

    private static decimal? ComoDecimal(object? valor) => valor switch
    {
        decimal d => d,
        int i => i,
        long l => l,
        double d => (decimal)d,
        float f => (decimal)f,
        short s => s,
        byte b => b,
        _ => decimal.TryParse(valor?.ToString(), System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var parsed) ? parsed : null,
    };

    /// <summary>
    /// Arma un CSV a partir de encabezados y filas ya resueltas. La coma decimal NO se toca: los números
    /// salen con punto, que es lo que Excel y LibreOffice interpretan igual en cualquier configuración regional.
    /// </summary>
    public static string ToCsv(IReadOnlyList<string> encabezados, IEnumerable<IReadOnlyList<object?>> filas)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(string.Join(',', encabezados.Select(EscapeCsv)));
        foreach (var fila in filas)
            sb.AppendLine(string.Join(',', fila.Select(EscapeCsv)));
        return sb.ToString();
    }

    /// <summary>
    /// Escapa un valor para CSV según RFC 4180: si trae coma, comilla o salto de línea, va entre comillas y
    /// las comillas internas se duplican.
    ///
    /// Se antepone una comilla simple a los valores que empiezan con `=`, `+`, `-` o `@`: son fórmulas en
    /// Excel y en LibreOffice. Un nombre de documento que empiece con `=` se ejecutaría al abrir el archivo
    /// en la máquina de quien lo recibe -- es el fallo de inyección de fórmulas, y no cuesta nada evitarlo.
    /// </summary>
    public static string EscapeCsv(object? valor)
    {
        if (valor is null) return string.Empty;
        var s = valor switch
        {
            DateTimeOffset d => d.ToString("yyyy-MM-dd HH:mm:ss"),
            DateOnly d => d.ToString("yyyy-MM-dd"),
            bool b => b ? "si" : "no",
            var f when f is IFormattable formattable && f is not string
                => formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            _ => valor.ToString() ?? string.Empty,
        };

        if (s.Length > 0 && (s[0] == '=' || s[0] == '+' || s[0] == '-' || s[0] == '@'))
            s = "'" + s;

        if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    /// <summary>
    /// Los encabezados de un informe guardado: la ETIQUETA que el administrador escribió en el constructor
    /// («Tipo», «Total»), no la clave interna del catálogo (`documentType`, `total`).
    ///
    /// Antes se exportaba la clave: el constructor guardaba y validaba las etiquetas y después nadie las leía,
    /// así que el CSV y el PDF que se adjunta a un oficio salían con nombres de columna del programa.
    /// Si una columna no tiene etiqueta declarada, se usa su clave para no perder la columna.
    /// </summary>
    public static IReadOnlyList<string> Headers(ReportDefinition definition, IReadOnlyList<string> columns)
    {
        var etiquetas = (definition.View?.Columns ?? [])
            .Where(c => c?.Key is not null)
            .GroupBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Label, StringComparer.OrdinalIgnoreCase);
        return columns
            .Select(c => etiquetas.TryGetValue(c, out var etiqueta) && !string.IsNullOrWhiteSpace(etiqueta) ? etiqueta : c)
            .ToList();
    }

    /// <summary>El valor como texto para una tabla de pantalla/HTML: igual que el PDF.</summary>
    public static string FormatValue(object? valor) => valor switch
    {
        null => "—",
        DateTimeOffset d => d.ToString("yyyy-MM-dd HH:mm:ss"),
        DateOnly d => d.ToString("yyyy-MM-dd"),
        bool b => b ? "si" : "no",
        IFormattable f when valor is not string => f.ToString(null, CultureInfo.InvariantCulture),
        _ => valor.ToString() ?? string.Empty,
    };
}
