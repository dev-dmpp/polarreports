// Definición de un informe configurable (2026-12-04).
//
// FORMA, Y DE DÓNDE SALE
// Es la misma que `WorkflowDefinitionEntity`: `Key`, `Name`, `Version`, `Published`, `Revision`. Un informe es
// una definición versionada, igual que un flujo: se edita un borrador, se publica una versión inmutable, y los
// informes ya guardados conservan la versión con la que se crearon. Ese patrón ya está resuelto y probado en
// este producto, así que no se inventa uno nuevo.
//
// La CONSULTA y la VISTA están separadas (patrón ToolJet): el mismo resultado se ve como tabla o como gráfico
// sin volver a consultar la base.
//
// SE GUARDA COMO JSON, NO COMO COLUMNAS
// La definición es un documento entero: tiene listas de agregados, de agrupaciones y de filtros. Repartirlo en
// siete tablas para leerlo siempre completo sería trabajo sin beneficio. Se guarda en una columna de texto
// (jsonb/JSON) y se valida al leer, contra el catálogo -- nunca se confía en lo que está guardado.
using System.Globalization;
using System.Text.Json.Serialization;

namespace PolarDev.Reports;

/// <summary>
/// Un operando de una columna calculada: una columna ya calculada del informe, o un número fijo.
/// No es un texto que se evalúa: es un valor con nombre. Por eso no hay `if`, ni `sum`, ni subconsultas.
/// </summary>
public sealed record ReportOperand(string Kind, string? Value)
{
    public static ReportOperand Column(string key) => new("column", key);
    public static ReportOperand Constant(decimal value) => new("constant", value.ToString(CultureInfo.InvariantCulture));
    public bool IsColumn => string.Equals(Kind, "column", StringComparison.OrdinalIgnoreCase);
    public bool IsConstant => string.Equals(Kind, "constant", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Una columna calculada: «Saldo = Ingresos − Egresos». Se arma en la pantalla con dos listas y un botón, y se
/// guarda como ÁRBOL, no como texto. Es la diferencia entre agregar un operador con una línea en un `switch` y
/// tener un motor de scripting que cada cliente escribe a su manera.
///
/// Operaciones: `add`, `subtract`, `multiply`, `divide`, `percent` (A es qué parte, B es el total).
/// </summary>
public sealed record ReportExpression(
    string As,
    string Op,
    ReportOperand Left,
    ReportOperand Right,
    string? Format = null);

public static class ReportExpressionOps
{
    public static readonly IReadOnlyList<(string Key, string Label)> All =
    [
        ("add", "A + B"),
        ("subtract", "A − B"),
        ("multiply", "A × B"),
        ("divide", "A ÷ B"),
        ("percent", "A como % de B"),
    ];

    public static bool IsValid(string? op) =>
        !string.IsNullOrEmpty(op) && All.Any(o => o.Key.Equals(op, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Evalúa una expresión sobre una fila ya calculada. Devuelve `null` cuando no hay número que dar: una
    /// columna que falta, un valor que no es número o una división por cero. `null` se muestra como «—»; un 0
    /// inventado mentiría sobre el saldo.
    /// </summary>
    public static decimal? Evaluate(ReportExpression expression, IReadOnlyDictionary<string, object?> row)
    {
        if (expression is null) return null;
        var a = Value(expression.Left, row);
        var b = Value(expression.Right, row);
        if (a is null || b is null) return null;
        return expression.Op.ToLowerInvariant() switch
        {
            "add" => a + b,
            "subtract" => a - b,
            "multiply" => a * b,
            "divide" => b == 0 ? null : a / b,
            "percent" => b == 0 ? null : a * 100 / b,
            _ => null,
        };
    }

    private static decimal? Value(ReportOperand operand, IReadOnlyDictionary<string, object?> row)
    {
        if (operand is null) return null;
        if (operand.IsConstant)
            return decimal.TryParse(operand.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var fijo) ? fijo : null;
        if (!operand.IsColumn || operand.Value is null) return null;
        if (!row.TryGetValue(operand.Value, out var valor) || valor is null) return null;
        return valor switch
        {
            decimal d => d,
            int i => i,
            long l => l,
            double d => (decimal)d,
            float f => (decimal)f,
            short sh => sh,
            byte by => by,
            bool bo => bo ? 1 : 0,
            string texto => decimal.TryParse(texto, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed) ? parsed : null,
            _ => null,
        };
    }
}

/// <summary>Un agregado: qué se cuenta o se suma, y con qué nombre sale en el resultado.</summary>
public sealed record ReportAggregateSpec(string Fn, string? Field, string As);

/// <summary>
/// Una condición. `Value` se interpreta según el tipo del campo y puede ser un hueco: `{{desde}}` se resuelve
/// con el parámetro declarado o con una variable del sistema (`{{hoy}}`, `{{actor}}`, `{{institucion}}`).
/// Un hueco que no está declarado es un error de la definición, no un texto literal: un informe que filtra por
/// la cadena "{{tipo}}" devuelve cero filas y no dice por qué.
/// </summary>
public sealed record ReportFilterSpec(string Field, string Op, string? Value);

/// <summary>
/// Un hueco declarado por el informe: se llena al ejecutarlo. Es parte de la definición y se versiona con
/// ella, así que un informe publicado conserva sus parámetros de esa versión. No es una tabla: es un campo
/// más del JSON que ya se guarda.
/// </summary>
public sealed record ReportParameter(
    string Key,
    string Label,
    string Kind,                      // text | number | date | boolean | select (vocabulario de ReportFieldKind)
    string? Default = null,
    bool Required = false,
    IReadOnlyList<string>? Options = null);

/// <summary>
/// Las variables que pone el servidor y nadie más: la fecha de hoy, quién ejecuta y el nombre de la
/// institución. No son parámetros del usuario y un valor enviado por el cliente con ese nombre se ignora.
/// </summary>
public static class ReportVariables
{
    public const string Today = "hoy";
    public const string Actor = "actor";
    public const string Institution = "institucion";

    public static readonly IReadOnlyList<(string Key, string Label, string Kind, string Description)> All =
    [
        (Today, "Fecha de hoy", "date", "La fecha del servidor al ejecutar el informe."),
        (Actor, "Persona que ejecuta", "text", "La cuenta autenticada que pide el informe."),
        (Institution, "Nombre de la institución", "text", "El ajuste Institucion:Nombre de la instalación."),
    ];

    public static bool IsSystem(string key) =>
        All.Any(v => v.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Los valores con los que corre un informe: lo que declaró la definición y lo que puso el servidor.</summary>
public sealed record ReportRunContext(
    IReadOnlyDictionary<string, string?> Values,
    string? Actor,
    string? Institution,
    DateOnly Today)
{
    /// <summary>Resuelve `{{clave}}` en un texto. Sin huecos, devuelve el texto tal cual.</summary>
    public string Resolve(string? text) => ReportTemplate.Resolve(text, key => Lookup(key));

    private string? Lookup(string key) => key.ToLowerInvariant() switch
    {
        ReportVariables.Today => Today.ToString("yyyy-MM-dd"),
        ReportVariables.Actor => Actor,
        ReportVariables.Institution => Institution,
        _ => Values.TryGetValue(key, out var value) ? value : null,
    };
}

/// <summary>
/// El reemplazo de `{{clave}}`. Es una función pura y corta, no un motor de plantillas: es el mismo mecanismo
/// que ya usan las plantillas de documento, con nombre propio para no copiarlo y para poder probarlo.
/// </summary>
public static class ReportTemplate
{
    /// <summary>Los huecos que aparecen en un texto, sin repetir y en orden de aparición.</summary>
    public static IReadOnlyList<string> Holes(string? text)
    {
        if (string.IsNullOrEmpty(text)) return [];
        var found = new List<string>();
        var i = 0;
        while (i < text.Length)
        {
            var start = text.IndexOf("{{", i, StringComparison.Ordinal);
            if (start < 0) break;
            var end = text.IndexOf("}}", start + 2, StringComparison.Ordinal);
            if (end < 0) break;
            var key = text[(start + 2)..end].Trim();
            if (key.Length > 0 && !found.Contains(key, StringComparer.OrdinalIgnoreCase)) found.Add(key);
            i = end + 2;
        }
        return found;
    }

    /// <summary>
    /// Reemplaza cada hueco con lo que devuelve el resolutor. Un hueco sin valor queda vacío: quien llama
    /// decide si eso es un error (parámetro obligatorio) antes de llegar acá.
    /// </summary>
    public static string Resolve(string? text, Func<string, string?> resolver)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains("{{", StringComparison.Ordinal)) return text ?? "";
        var sb = new System.Text.StringBuilder(text.Length);
        var i = 0;
        while (i < text.Length)
        {
            var start = text.IndexOf("{{", i, StringComparison.Ordinal);
            if (start < 0) { sb.Append(text, i, text.Length - i); break; }
            sb.Append(text, i, start - i);
            var end = text.IndexOf("}}", start + 2, StringComparison.Ordinal);
            if (end < 0) { sb.Append(text, start, text.Length - start); break; }
            var key = text[(start + 2)..end].Trim();
            sb.Append(resolver(key) ?? "");
            i = end + 2;
        }
        return sb.ToString();
    }
}

/// <summary>Cómo se ordena. Por un agregado o por una agrupación.</summary>
public sealed record ReportOrderSpec(string Field, bool Desc);

/// <summary>La consulta: qué fuente, qué se agrega, por qué se agrupa y qué se filtra.</summary>
public sealed record ReportQuerySpec(
    string Source,
    IReadOnlyList<ReportAggregateSpec> Aggregate,
    IReadOnlyList<string> GroupBy,
    IReadOnlyList<ReportFilterSpec> Filter,
    IReadOnlyList<ReportOrderSpec> OrderBy,
    int Limit = 500,
    IReadOnlyList<ReportExpression>? Expressions = null);

/// <summary>
/// La vista: cómo se dibuja el resultado. `Columns` son las claves de salida (las de `Aggregate` o las de
/// `GroupBy`); el gráfico es opcional y `None` significa «solo tabla».
/// </summary>
public sealed record ReportViewSpec(
    string Type,                      // "table" | "chart" | "number"
    IReadOnlyList<ReportColumnView> Columns,
    ReportChartSpec? Chart = null,
    ReportLetterhead? Letterhead = null,
    ReportBands? Bands = null);

/// <summary>
/// El formato de una columna. Es una lista CERRADA, no un patrón libre: `yyyy-MM-dd` es una mini-sintaxis más
/// que nadie de la institución va a escribir bien, y el error se ve recién en el PDF. `null` = sin formato.
/// </summary>
public static class ReportColumnFormat
{
    public const string None = "";
    public const string Date = "date";             // 2026-12-27
    public const string DateTime = "datetime";     // 2026-12-27 14:05
    // Los ejemplos son los de Panamá (es-PA): coma para miles, punto para decimales. Poner «1.234,5» en el
    // comentario sería documentar el formato de otro país.
    public const string Number = "number";         // 1,234.5
    public const string Integer = "integer";       // 1,235
    public const string Percent = "percent";       // 42.0 %

    public static readonly IReadOnlyList<(string Key, string Label)> All =
    [
        (None, "Sin formato"),
        (Date, "Fecha"),
        (DateTime, "Fecha y hora"),
        (Number, "Número con decimales"),
        (Integer, "Número entero"),
        (Percent, "Porcentaje"),
    ];

    public static bool IsValid(string? format) =>
        string.IsNullOrEmpty(format) || All.Any(f => f.Key.Equals(format, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Los tipos que puede tener un dato de un informe. Es la lista CERRADA y la única fuente: la pantalla la pide
/// al servidor en vez de escribir sus propias `<option>`. Antes estaba copiada en el HTML y en el JavaScript, así
/// que agregar un tipo obligaba a tocar tres archivos, dos de ellos sin compilador que avisara.
/// </summary>
public static class ReportParameterKind
{
    public const string Text = "text";
    public const string Number = "number";
    public const string Date = "date";
    public const string Boolean = "boolean";
    public const string Select = "select";

    public static readonly IReadOnlyList<(string Key, string Label)> All =
    [
        (Text, "Texto"),
        (Number, "Número"),
        (Date, "Fecha"),
        (Boolean, "Sí o no"),
        (Select, "Lista de valores"),
    ];

    public static bool IsValid(string? kind) =>
        !string.IsNullOrEmpty(kind) && All.Any(k => k.Key.Equals(kind, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Una regla de color para una columna: «si el valor es mayor que 100, en rojo». Es una lista CERRADA de
/// comparaciones (`gt`, `gte`, `lt`, `lte`, `eq`, `ne`) contra un número fijo, y un color de una paleta de tres.
///
/// Por qué así y no un campo de condición: una condición escrita a mano (`total > 100 && tipo == "Oficio"`) es
/// el primer paso del motor de expresiones que este producto evita a propósito. Con comparación y número fijo
/// se cubre lo que se pide de verdad -- «lo que pasa del tope, en rojo» -- y no hay nada que mantener.
/// </summary>
public sealed record ReportCellRule(string Op, decimal Value, string Tone);

public static class ReportCellRules
{
    /// <summary>Los tres tonos. No es un selector de color libre: tres alcanzan para avisar y no hay que
    /// explicar contraste ni accesibilidad a nadie.</summary>
    public static readonly IReadOnlyList<(string Key, string Label)> Tones =
    [
        ("danger", "Rojo (alerta)"),
        ("warning", "Ámbar (atención)"),
        ("ok", "Verde (en orden)"),
    ];

    public static readonly IReadOnlyList<(string Key, string Label)> Comparisons =
    [
        ("gt", "es mayor que"),
        ("gte", "es mayor o igual que"),
        ("lt", "es menor que"),
        ("lte", "es menor o igual que"),
        ("eq", "es igual a"),
        ("ne", "es distinto de"),
    ];

    public static bool IsValidTone(string? tone) =>
        !string.IsNullOrEmpty(tone) && Tones.Any(t => t.Key.Equals(tone, StringComparison.OrdinalIgnoreCase));

    public static bool IsValidComparison(string? op) =>
        !string.IsNullOrEmpty(op) && Comparisons.Any(c => c.Key.Equals(op, StringComparison.OrdinalIgnoreCase));

    /// <summary>El tono que corresponde al valor, o `null` si ninguna regla aplica. La PRIMERA que cumple gana:
    /// el orden es la prioridad, y así una regla «rojo si mayor que 100» puede ir antes que «ámbar si mayor que 50».</summary>
    public static string? ToneFor(IReadOnlyList<ReportCellRule>? rules, object? value)
    {
        if (rules is null || rules.Count == 0 || value is null) return null;
        if (!TryNumber(value, out var numero)) return null;
        foreach (var rule in rules)
        {
            if (rule is null || !IsValidTone(rule.Tone)) continue;
            var cumple = rule.Op?.ToLowerInvariant() switch
            {
                "gt" => numero > rule.Value,
                "gte" => numero >= rule.Value,
                "lt" => numero < rule.Value,
                "lte" => numero <= rule.Value,
                "eq" => numero == rule.Value,
                "ne" => numero != rule.Value,
                _ => false,
            };
            if (cumple) return rule.Tone.ToLowerInvariant();
        }
        return null;
    }

    private static bool TryNumber(object value, out decimal numero)
    {
        numero = 0;
        return value switch
        {
            decimal d => (numero = d) == d,
            int i => (numero = i) == i,
            long l => (numero = l) == l,
            double d => (numero = (decimal)d) == (decimal)d,
            float f => (numero = (decimal)f) == (decimal)f,
            short sh => (numero = sh) == sh,
            byte b => (numero = b) == b,
            _ => decimal.TryParse(value.ToString(), System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out numero),
        };
    }
}

public sealed record ReportColumnView(string Key, string Label, string? Format = null,
    IReadOnlyList<ReportCellRule>? Rules = null);

public sealed record ReportChartSpec(string Kind, string X, string Y);   // kind: bar | line | pie

/// <summary>
/// El membrete y el pie del PDF: lo que JasperReports llama bandas y acá son dos textos, porque nadie de la
/// institución va a arrastrar cuadros en un diseñador. Los dos admiten huecos (`{{institucion}}`, `{{hoy}}`,
/// `{{actor}}`) y se resuelven al ejecutar, igual que un filtro. `LogoPath` es la ruta del logo dentro del
/// almacenamiento de la instalación; vacío = sin logo.
/// </summary>
public sealed record ReportLetterhead(
    string? Header = null,     // línea bajo el nombre de la institución, p. ej. «Dirección de Archivo»
    string? Footer = null,     // pie de cada página; si es null se usa el de siempre (título · generado)
    string? LogoPath = null);  // ruta al PNG del logo

/// <summary>
/// Bloques de contenido además de la tabla. **No** es un diseñador de bandas: son dos bloques con nombre, en
/// un lugar fijo y con alto calculado por el texto.
///
///   - `Summary`: un texto ANTES de la tabla (el objeto del acta, la constancia).
///   - `Signature`: líneas DESPUÉS de la tabla, al final de la última página (nombre, cargo, fecha).
///
/// Es lo que hace falta para un acta con firmas. Lo que NO hay, a propósito: posicionar cada elemento con
/// coordenadas, bandas que se estiran, subinformes. Eso es un motor de paginación completo y no hay un caso
/// que lo pida.
/// </summary>
public sealed record ReportBands(string? Summary = null, string? Signature = null);

public static class ReportLetterheadRules
{
    /// <summary>Lo que se puede usar en el membrete y el pie: los mismos huecos que un filtro, nada nuevo.</summary>
    public static IReadOnlyList<string> Holes(ReportLetterhead? letterhead) =>
        ReportTemplate.Holes(letterhead?.Header).Concat(ReportTemplate.Holes(letterhead?.Footer))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Un logo tiene que ser un PNG o un JPG: no se abre cualquier archivo como imagen.</summary>
    public static bool LogoIsImage(string? path) =>
        string.IsNullOrWhiteSpace(path) ||
        path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// La definición completa. `Version`/`Published`/`Revision` replican el patrón del motor de flujos a
/// propósito: es lo que el producto ya sabe hacer y lo que el administrador ya vio en el editor de procesos.
/// </summary>
/// <summary>Programación de un informe publicado (2026-12-18): frecuencia, hora UTC, destinatario
/// por rol y estado de últimas ejecuciones/reintentos. Se guarda dentro del JSON de la definición.</summary>
public sealed record ReportScheduleSpec(
    string Frequency,                 // daily | weekly | monthly
    int HourUtc,
    int? DayOfWeek = null,            // 0-6 para weekly (0 = domingo)
    int? DayOfMonth = null,            // 1-28 para monthly
    string TargetRole = "admin",
    bool Enabled = true,
    DateTimeOffset? NextRunAt = null,
    DateTimeOffset? LastRunAt = null,
    int Failures = 0,
    string? LastError = null);

/// <summary>Calcula la próxima ocurrencia UTC de una programación y valida sus parámetros.</summary>
public static class ReportScheduleCalculator
{
    public static DateTimeOffset Next(ReportScheduleSpec schedule, DateTimeOffset after)
    {
        var utc = after.UtcDateTime;
        var candidate = new DateTime(utc.Year, utc.Month, utc.Day, schedule.HourUtc, 0, 0, DateTimeKind.Utc);
        if (candidate <= utc) candidate = candidate.AddDays(1);
        var freq = schedule.Frequency.ToLowerInvariant();
        if (freq == "daily") return new DateTimeOffset(candidate, TimeSpan.Zero);
        if (freq == "weekly")
        {
            var target = schedule.DayOfWeek ?? 1;
            while ((int)candidate.DayOfWeek != target) candidate = candidate.AddDays(1);
            return new DateTimeOffset(candidate, TimeSpan.Zero);
        }
        var day = Math.Clamp(schedule.DayOfMonth ?? 1, 1, 28);
        while (true)
        {
            var next = new DateTime(candidate.Year, candidate.Month, day, schedule.HourUtc, 0, 0, DateTimeKind.Utc);
            if (next > utc) return new DateTimeOffset(next, TimeSpan.Zero);
            candidate = candidate.AddMonths(1);
        }
    }

    public static IReadOnlyList<string> Validate(ReportScheduleSpec schedule)
    {
        var errors = new List<string>();
        var freq = schedule.Frequency?.ToLowerInvariant() ?? "";
        if (freq is not ("daily" or "weekly" or "monthly"))
            errors.Add("La frecuencia debe ser daily, weekly o monthly.");
        if (schedule.HourUtc is < 0 or > 23) errors.Add("La hora UTC debe estar entre 0 y 23.");
        if (freq == "weekly" && (schedule.DayOfWeek is < 0 or > 6)) errors.Add("El día semanal debe estar entre 0 y 6.");
        if (freq == "monthly" && (schedule.DayOfMonth is < 1 or > 28)) errors.Add("El día mensual debe estar entre 1 y 28.");
        if (string.IsNullOrWhiteSpace(schedule.TargetRole)) errors.Add("Indique el rol destinatario del informe programado.");
        return errors;
    }
}

public sealed record ReportDefinition(
    string Key,
    string Name,
    ReportQuerySpec Query,
    ReportViewSpec View,
    int Version = 0,
    bool Published = false,
    int Revision = 0,
    ReportScheduleSpec? Schedule = null,
    IReadOnlyList<ReportParameter>? Parameters = null)
{
    /// <summary>
    /// Devuelve los problemas de la definición, o una lista vacía si es válida. Se valida contra el catálogo
    /// SIEMPRE: al guardar y al ejecutar. Una definición guardada puede quedar inválida si el catálogo cambia,
    /// y en ese caso se dice cuál es el problema en vez de ejecutar algo distinto de lo que la persona cree.
    /// </summary>
    public IReadOnlyList<string> Validate(IEnumerable<ReportSource>? catalog = null)
    {
        var errores = new List<string>();
        if (Query is null) { errores.Add("La definición no tiene consulta."); return errores; }
        var aggregate = Query.Aggregate ?? [];
        var groupBy = Query.GroupBy ?? [];
        var filter = Query.Filter ?? [];
        var orderBy = Query.OrderBy ?? [];
        var sources = catalog ?? ReportCatalog.Sources;
        var source = ReportCatalog.FindSource(sources, Query.Source);
        if (source is null)
        {
            errores.Add($"La fuente «{Query.Source}» no existe.");
            return errores;   // sin fuente no tiene sentido seguir validando campos
        }

        if (aggregate.Count == 0 && groupBy.Count == 0)
            errores.Add("El informe no tiene columnas: agregue al menos un agregado o una agrupación.");

        // Los nombres de salida no se pueden repetir: dos columnas con la misma clave se pisan en la vista.
        var salidas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in aggregate)
        {
            if (a is null) { errores.Add("Un agregado está vacío."); continue; }
            if (!Enum.TryParse<ReportAggregate>(a.Fn, true, out var fn))
            { errores.Add($"El agregado «{a.Fn}» no es válido."); continue; }
            if (string.IsNullOrWhiteSpace(a.As))
            { errores.Add("Un agregado no tiene nombre de salida."); continue; }
            if (fn != ReportAggregate.Count)
            {
                if (string.IsNullOrWhiteSpace(a.Field))
                { errores.Add($"El agregado {a.Fn} necesita un campo."); continue; }
                if (!ReportCatalog.AllowsIn(sources, Query.Source, a.Field!, fn))
                    errores.Add($"El campo «{a.Field}» no admite {a.Fn}.");
            }
            if (!salidas.Add(a.As))
                errores.Add($"Hay dos columnas llamadas «{a.As}».");
        }

        foreach (var g in groupBy)
        {
            if (g is null) { errores.Add("Un campo de agrupación está vacío."); continue; }
            if (g.StartsWith("metadata:", StringComparison.OrdinalIgnoreCase))
            { errores.Add("Agrupar por metadatos no está soportado; filtre por metadatos o agrupe por un campo del catálogo."); continue; }
            var campo = ReportCatalog.FindField(sources, Query.Source, g);
            if (campo is null)
            { errores.Add($"El campo de agrupación «{g}» no existe."); continue; }
            if (campo is { Groupable: false })
                errores.Add($"El campo «{g}» no se puede agrupar.");
            if (!salidas.Add(g))
                errores.Add($"Hay dos columnas llamadas «{g}».");
        }

        foreach (var f in filter)
        {
            if (f is null) { errores.Add("Un filtro está vacío."); continue; }
            var esMetadata = f.Field.StartsWith("metadata:", StringComparison.OrdinalIgnoreCase);
            var campo = ReportCatalog.FindField(sources, Query.Source, f.Field);
            if (campo is null && !esMetadata)
            { errores.Add($"El campo de filtro «{f.Field}» no existe."); continue; }
            if (campo is { Filterable: false })
                errores.Add($"El campo «{f.Field}» no se puede filtrar.");
            if (!Ops.All.Contains(f.Op, StringComparer.OrdinalIgnoreCase))
            { errores.Add($"El operador «{f.Op}» no es válido."); continue; }
            var op = f.Op.ToLowerInvariant();
            var kind = esMetadata ? ReportFieldKind.Text : campo?.Kind;
            var permitidos = kind switch
            {
                ReportFieldKind.Text => new[] { "eq", "ne", "contains", "startswith", "isempty", "isnotempty", "in" },
                ReportFieldKind.Number => new[] { "eq", "ne", "gt", "gte", "lt", "lte", "in", "between" },
                ReportFieldKind.Date => new[] { "eq", "ne", "gt", "gte", "lt", "lte", "in", "between" },
                ReportFieldKind.Boolean => new[] { "eq", "ne" },
                _ => [],
            };
            if (!permitidos.Contains(op))
                errores.Add($"El operador «{f.Op}» no aplica al campo «{f.Field}».");
            else if (Ops.NeedsValue(f.Op))
            {
                if (string.IsNullOrWhiteSpace(f.Value))
                    errores.Add($"El filtro sobre «{f.Field}» necesita un valor.");
                else if (op == "between")
                {
                    // Un rango necesita DOS extremos. Con uno solo no es un rango: es un filtro mal escrito, y
                    // adivinarlo (usar el mismo valor para los dos) devolvería un solo día sin avisar.
                    var partes = (f.Value ?? "").Split(',', StringSplitOptions.TrimEntries);
                    if (partes.Length != 2 || partes.Any(string.IsNullOrWhiteSpace))
                        errores.Add($"El rango sobre «{f.Field}» necesita dos valores separados por coma (desde, hasta).");
                    else
                    {
                        var huecos = ReportTemplate.Holes(f.Value);
                        foreach (var parte in partes.Where(p => ReportTemplate.Holes(p).Count == 0))
                            if (!ValorValido(kind, f.Field, parte))
                                errores.Add($"El valor «{parte}» del rango sobre «{f.Field}» no es válido para su tipo.");
                    }
                }
                else
                {
                    // Un valor con huecos NO se valida como literal: `{{hoy}}` no es una fecha todavía. Lo que
                    // se valida es que el TIPO del hueco sirva para el campo -- un dato de texto en un filtro
                    // de fecha es un error que se ve ahora y no al ejecutar.
                    var huecos = ReportTemplate.Holes(f.Value);
                    if (huecos.Count > 0)
                    {
                        var declarados = (Parameters ?? []).Where(x => x is not null)
                            .ToDictionary(x => x.Key, x => x, StringComparer.OrdinalIgnoreCase);
                        foreach (var hueco in huecos)
                        {
                            var tipoHueco = ReportVariables.IsSystem(hueco)
                                ? ReportVariables.All.First(v => v.Key.Equals(hueco, StringComparison.OrdinalIgnoreCase)).Kind
                                : declarados.TryGetValue(hueco, out var decl) ? decl.Kind : null;
                            if (tipoHueco is null) continue;   // el hueco sin declarar ya se reporta aparte
                            if (!HoleFits(kind, ParseKind(tipoHueco)))
                                errores.Add($"El dato «{hueco}» es de tipo {tipoHueco} y el campo «{f.Field}» espera {kind?.ToString().ToLowerInvariant()}.");
                        }
                    }
                    else
                    {
                        var partes = op == "in"
                            ? (f.Value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            : new[] { (f.Value ?? "").Trim() };
                        if (partes.Length == 0 || !partes.All(p => ValorValido(kind, f.Field, p)))
                            errores.Add($"El valor del filtro sobre «{f.Field}» no es válido para su tipo.");
                    }
                }
            }
        }

        // Columnas calculadas. Se validan en ORDEN: una expresión solo puede usar columnas que ya existen
        // (agregados, agrupaciones o expresiones anteriores). Eso hace imposible un ciclo sin necesidad de
        // detectarlo: no hay forma de referirse a una columna posterior.
        var expresiones = Query.Expressions ?? [];
        var disponibles = new HashSet<string>(salidas, StringComparer.OrdinalIgnoreCase);
        foreach (var e in expresiones)
        {
            if (e is null) { errores.Add("Una columna calculada está vacía."); continue; }
            if (string.IsNullOrWhiteSpace(e.As)) { errores.Add("Una columna calculada no tiene nombre."); continue; }
            if (!ReportExpressionOps.IsValid(e.Op))
            { errores.Add($"La operación «{e.Op}» de la columna «{e.As}» no existe."); continue; }
            if (!salidas.Add(e.As)) { errores.Add($"Hay dos columnas llamadas «{e.As}»."); continue; }
            foreach (var operando in new[] { e.Left, e.Right })
            {
                if (operando is null) { errores.Add($"La columna «{e.As}» tiene un operando vacío."); continue; }
                if (operando.IsConstant)
                {
                    if (!decimal.TryParse(operando.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                        errores.Add($"La constante «{operando.Value}» de «{e.As}» no es un número.");
                    continue;
                }
                if (!operando.IsColumn)
                { errores.Add($"El operando «{operando.Kind}» de «{e.As}» no existe."); continue; }
                if (!disponibles.Contains(operando.Value ?? ""))
                    errores.Add($"La columna «{e.As}» usa «{operando.Value}», que no está antes en el informe.");
            }
            if (!string.IsNullOrEmpty(e.Format) && !ReportColumnFormat.IsValid(e.Format))
                errores.Add($"La columna «{e.As}» tiene un formato «{e.Format}» que no existe.");
            disponibles.Add(e.As);
        }

        // El orden se valida DESPUÉS de las columnas calculadas: ordenar por «saldo» es válido si «saldo» es una
        // de ellas. Antes se validaba antes y rechazaba un informe correcto.
        foreach (var o in orderBy)
            if (o is null || !salidas.Contains(o.Field ?? ""))
                errores.Add($"No se puede ordenar por «{o?.Field}»: no es una columna del informe.");

        if (Query.Limit is < 1 or > 5000)
            errores.Add("El límite debe estar entre 1 y 5000 filas.");

        errores.AddRange(ValidateParameters());

        // La vista tiene que referirse a columnas que existen, o el informe se vería vacío sin decir por qué.
        if (View is null)
            errores.Add("La definición no tiene vista.");
        else
        {
            var viewColumns = View.Columns ?? [];
            foreach (var c in viewColumns)
            {
                if (c?.Key is not { } key || !salidas.Contains(key))
                    errores.Add($"La columna «{c?.Key ?? ""}» de la vista no existe en el resultado.");
                else if (!ReportColumnFormat.IsValid(c.Format))
                    errores.Add($"La columna «{c.Key}» tiene un formato «{c.Format}» que no existe.");
                else if (c.Rules is { Count: > 0 } reglas)
                {
                    foreach (var regla in reglas)
                    {
                        if (regla is null) { errores.Add($"Una regla de color de «{c.Key}» está vacía."); continue; }
                        if (!ReportCellRules.IsValidComparison(regla.Op))
                            errores.Add($"La regla de color de «{c.Key}» usa «{regla.Op}», que no es una comparación válida.");
                        if (!ReportCellRules.IsValidTone(regla.Tone))
                            errores.Add($"La regla de color de «{c.Key}» usa un tono «{regla.Tone}» que no existe.");
                    }
                }
            }
            if (View.Chart is { } ch)
            {
                if (!salidas.Contains(ch.X)) errores.Add($"El eje X «{ch.X}» no existe en el resultado.");
                if (!salidas.Contains(ch.Y)) errores.Add($"El eje Y «{ch.Y}» no existe en el resultado.");
            }
            if (viewColumns.Count == 0)
                errores.Add("La vista no tiene columnas.");
            if (View.Letterhead is { } membrete)
            {
                if (!ReportLetterheadRules.LogoIsImage(membrete.LogoPath))
                    errores.Add("El logo del informe tiene que ser PNG o JPG.");
                foreach (var hueco in ReportLetterheadRules.Holes(membrete))
                    if (!ReportVariables.IsSystem(hueco))
                        errores.Add($"El membrete usa «{{{{{hueco}}}}}»: solo admite variables del sistema (hoy, actor, institucion).");
            }
            if (View.Bands is { } bandas)
            {
                var huecos = ReportTemplate.Holes(bandas.Summary).Concat(ReportTemplate.Holes(bandas.Signature))
                    .Distinct(StringComparer.OrdinalIgnoreCase);
                foreach (var hueco in huecos)
                    if (!ReportVariables.IsSystem(hueco))
                        errores.Add($"Un bloque del informe usa «{{{{{hueco}}}}}»: solo admite variables del sistema (hoy, actor, institucion).");
            }
        }
        if (Schedule is { } schedule)
            errores.AddRange(ReportScheduleCalculator.Validate(schedule));

        return errores;
    }

    /// <summary>
    /// Los parámetros y los huecos que usan. Tres reglas, cada una con su motivo:
    ///   1. clave válida y única -- `{{clave}}` tiene que ser inequívoco;
    ///   2. ningún hueco sin declarar -- un informe que filtra por la cadena "{{tipo}}" miente con cero filas;
    ///   3. un programado no puede tener obligatorios sin defecto -- fallaría solo todos los días.
    /// </summary>
    public IReadOnlyList<string> ValidateParameters()
    {
        var errores = new List<string>();
        var parametros = Parameters ?? [];
        var claves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in parametros)
        {
            if (p is null) { errores.Add("Un parámetro está vacío."); continue; }
            if (string.IsNullOrWhiteSpace(p.Key) || !System.Text.RegularExpressions.Regex.IsMatch(p.Key, "^[A-Za-z][A-Za-z0-9_]*$"))
            { errores.Add($"La clave del parámetro «{p.Key}» no es válida: empiece con una letra y use letras, números o guion bajo."); continue; }
            if (ReportVariables.IsSystem(p.Key))
            { errores.Add($"«{p.Key}» es una variable del sistema y no se puede declarar como parámetro."); continue; }
            if (!claves.Add(p.Key)) { errores.Add($"Hay dos parámetros llamados «{p.Key}»."); continue; }
            if (string.IsNullOrWhiteSpace(p.Label)) errores.Add($"El parámetro «{p.Key}» no tiene etiqueta.");
            var kind = ParseKind(p.Kind);
            if (kind is null) { errores.Add($"El parámetro «{p.Key}» tiene un tipo «{p.Kind}» que no existe."); continue; }
            if (IsSelect(p))
            {
                // La lista se guarda CON la definición, no se consulta al catálogo al ejecutar: un informe
                // publicado en 2026 tiene que seguir dando el mismo resultado aunque el catálogo cambie.
                var opciones = (p.Options ?? []).Where(o => !string.IsNullOrWhiteSpace(o)).ToList();
                if (opciones.Count == 0)
                    errores.Add($"El dato «{p.Key}» es una lista y no tiene opciones.");
                else if (opciones.Count != opciones.Distinct(StringComparer.OrdinalIgnoreCase).Count())
                    errores.Add($"La lista del dato «{p.Key}» tiene valores repetidos.");
                if (p.Default is { Length: > 0 } && opciones.Count > 0 &&
                    !opciones.Contains(p.Default, StringComparer.OrdinalIgnoreCase))
                    errores.Add($"El valor por defecto de «{p.Key}» no está en su lista.");
            }
            else if (p.Default is { Length: > 0 } && !ValorValido(kind, "", p.Default))
                errores.Add($"El valor por defecto de «{p.Key}» no es válido para su tipo.");
            if (!IsSelect(p) && (p.Options?.Count ?? 0) > 0)
                errores.Add($"El dato «{p.Key}» declara opciones pero no es una lista.");
            if (Schedule is { Enabled: true } && p.Required && string.IsNullOrWhiteSpace(p.Default))
                errores.Add($"El informe se ejecuta solo: el parámetro obligatorio «{p.Key}» necesita un valor por defecto.");
        }

        // Todo hueco que aparezca en un filtro tiene que estar declarado (parámetro o variable del sistema).
        foreach (var f in Query.Filter ?? [])
        {
            if (f?.Value is null) continue;
            foreach (var hueco in ReportTemplate.Holes(f.Value))
                if (!claves.Contains(hueco) && !ReportVariables.IsSystem(hueco))
                    errores.Add($"El filtro usa «{{{{{hueco}}}}}» pero no hay un parámetro con esa clave.");
        }
        return errores;
    }

    /// <summary>Un hueco sirve si su tipo es el del campo, o si el campo es texto (todo se puede escribir).</summary>
    private static bool HoleFits(ReportFieldKind? field, ReportFieldKind? hole) =>
        hole is null || field is null || field == hole || field == ReportFieldKind.Text;

    private static ReportFieldKind? ParseKind(string? kind) => kind?.ToLowerInvariant() switch
    {
        ReportParameterKind.Text => ReportFieldKind.Text,
        ReportParameterKind.Number => ReportFieldKind.Number,
        ReportParameterKind.Date => ReportFieldKind.Date,
        ReportParameterKind.Boolean => ReportFieldKind.Boolean,
        // `select` es un texto con lista cerrada: se valida contra `Options`, no contra la forma del texto.
        ReportParameterKind.Select => ReportFieldKind.Text,
        _ => null,
    };

    /// <summary>Si el parámetro es una lista cerrada de valores.</summary>
    public static bool IsSelect(ReportParameter p) =>
        string.Equals(p.Kind, ReportParameterKind.Select, StringComparison.OrdinalIgnoreCase);

    private static bool ValorValido(ReportFieldKind? kind, string field, string value)
    {
        if (kind is null) return true;
        var f = field.ToLowerInvariant();
        return kind switch
        {
            ReportFieldKind.Number => f is "year" or "month" or "foldercount"
                ? int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)
                : f == "sizebytes"
                    ? long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)
                    : decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _),
            ReportFieldKind.Date => f is "createdat" or "occurredat"
                ? DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                : DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            ReportFieldKind.Boolean => bool.TryParse(value, out _),
            _ => true,
        };
    }
}

/// <summary>Operadores admitidos. Lista cerrada: no hay forma de que un filtro se convierta en SQL.</summary>
public static class Ops
{
    // `between` es el rango en UN campo («del 1 al 31»), con los dos extremos separados por coma. Sin él había
    // que armar dos filtros sobre la misma fecha y recordar que el segundo tenía que ser «menor o igual»; con
    // parámetros, además, había que declarar dos datos para una sola pregunta.
    public static readonly string[] All =
        ["eq", "ne", "contains", "startswith", "gt", "gte", "lt", "lte", "in", "between", "isempty", "isnotempty"];

    public static bool NeedsValue(string op) =>
        !op.Equals("isempty", StringComparison.OrdinalIgnoreCase) &&
        !op.Equals("isnotempty", StringComparison.OrdinalIgnoreCase);

    /// <summary>Los operadores que se ofrecen para un tipo de campo, en el orden en que se muestran.</summary>
    public static IReadOnlyList<(string Key, string Label)> ForKind(ReportFieldKind kind) => kind switch
    {
        ReportFieldKind.Text =>
        [
            ("eq", "es igual a"), ("ne", "es distinto de"), ("contains", "contiene"),
            ("startswith", "empieza con"), ("in", "es uno de"), ("isempty", "está vacío"), ("isnotempty", "no está vacío"),
        ],
        ReportFieldKind.Number =>
        [
            ("eq", "es igual a"), ("ne", "es distinto de"), ("gt", "es mayor que"), ("gte", "es mayor o igual que"),
            ("lt", "es menor que"), ("lte", "es menor o igual que"), ("between", "está entre"), ("in", "es uno de"),
        ],
        ReportFieldKind.Date =>
        [
            ("eq", "es el día"), ("ne", "no es el día"), ("gte", "desde"), ("lte", "hasta"),
            ("between", "está entre"), ("gt", "después de"), ("lt", "antes de"),
        ],
        ReportFieldKind.Boolean => [("eq", "es"), ("ne", "no es")],
        _ => [],
    };
}
