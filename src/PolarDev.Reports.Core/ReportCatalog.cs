// Catálogo de fuentes y campos: lista blanca del host.
//
// LA REGLA QUE NO SE ROMPE
// El `source` y el `field` de una definición se resuelven contra las fuentes que el host registra, por nombre.
// Nunca se interpola texto en una consulta: un campo que no está en el catálogo no se ejecuta. El paquete no
// trae fuentes fijas: cada host declara las suyas como `ReportSource`.
namespace PolarDev.Reports;

/// <summary>Tipo de valor de un campo. Decide qué operaciones y qué agregados tienen sentido.</summary>
public enum ReportFieldKind { Text, Number, Date, Boolean }

/// <summary>Cómo se puede agregar un campo. `Count` vale para cualquiera; `Sum`/`Avg` solo para números.</summary>
public enum ReportAggregate { Count, Sum, Average, Min, Max }

/// <summary>
/// Un campo elegible: su nombre en la definición, su etiqueta y de dónde sale. Para un metadato la clave puede
/// ser `metadata:{clave}` y se valida contra el esquema del host.
/// </summary>
public sealed record ReportField(
    string Key,
    string Label,
    ReportFieldKind Kind,
    bool Groupable = true,
    bool Filterable = true,
    bool Aggregatable = true);

/// <summary>
/// Una fuente de datos: lista blanca cerrada de campos. Lo que no está en el catálogo no se puede consultar.
/// </summary>
public sealed record ReportSource(string Key, string Label, IReadOnlyList<ReportField> Fields);

/// <summary>Un origen de lista para los parámetros de tipo `select` (key del origen, etiqueta visible).</summary>
public sealed record ReportOptionSource(string Key, string Label);

/// <summary>Utilidades de catálogo sobre las fuentes que declara el host. No hay catálogo global fijo.</summary>
public static class ReportCatalog
{
    public static ReportSource? FindSource(IEnumerable<ReportSource> sources, string key) =>
        sources.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    public static ReportField? FindField(IEnumerable<ReportSource> sources, string sourceKey, string fieldKey)
    {
        var source = FindSource(sources, sourceKey);
        if (source is null) return null;
        // Un campo `metadata:clave` no está en la lista fija: se valida contra el esquema en tiempo de
        // ejecución. Aquí solo se acepta la forma.
        if (fieldKey.StartsWith("metadata:", StringComparison.OrdinalIgnoreCase)) return null;
        return source.Fields.FirstOrDefault(x => x.Key.Equals(fieldKey, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Si el campo admite este agregado. Es la validación que impide «sumar el título».</summary>
    public static bool AllowsIn(IEnumerable<ReportSource> sources, string sourceKey, string fieldKey, ReportAggregate fn)
    {
        var field = FindField(sources, sourceKey, fieldKey);
        if (field is null) return false;
        return fn switch
        {
            ReportAggregate.Count => true,
            ReportAggregate.Sum or ReportAggregate.Average => field.Kind == ReportFieldKind.Number,
            ReportAggregate.Min or ReportAggregate.Max =>
                field.Kind is ReportFieldKind.Number or ReportFieldKind.Date,
            _ => false,
        };
    }

    /// <summary>Catálogo en la forma que consume la pantalla: sin exponer la estructura interna.</summary>
    public static object ForClient(IEnumerable<ReportSource> sources) => sources.Select(s => new
    {
        key = s.Key,
        label = s.Label,
        fields = s.Fields.Select(f => new
        {
            key = f.Key,
            label = f.Label,
            kind = f.Kind.ToString().ToLowerInvariant(),
            groupable = f.Groupable,
            filterable = f.Filterable,
            aggregatable = f.Aggregatable,
            ops = Ops.ForKind(f.Kind).Select(o => new { key = o.Key, label = o.Label }),
        }),
    });

    /// <summary>Orígenes de lista en la forma de la pantalla.</summary>
    public static object OptionSourcesForClient(IEnumerable<ReportOptionSource> optionSources) =>
        optionSources.Select(o => new { key = o.Key, label = o.Label });

    /// <summary>Las listas cerradas del constructor: tipos de dato, formatos, operadores, tonos y orígenes.</summary>
    public static object ChoicesForClient(IEnumerable<ReportOptionSource>? optionSources = null) => new
    {
        parameterKinds = ReportParameterKind.All.Select(k => new { key = k.Key, label = k.Label }),
        expressionOps = ReportExpressionOps.All.Select(o => new { key = o.Key, label = o.Label }),
        cellTones = ReportCellRules.Tones.Select(t => new { key = t.Key, label = t.Label }),
        cellComparisons = ReportCellRules.Comparisons.Select(c => new { key = c.Key, label = c.Label }),
        columnFormats = ReportColumnFormat.All.Select(f => new { key = f.Key, label = f.Label }),
        optionSources = (optionSources ?? []).Select(o => new { key = o.Key, label = o.Label }),
        operatorsByKind = Enum.GetValues<ReportFieldKind>().ToDictionary(
            k => k.ToString().ToLowerInvariant(),
            k => Ops.ForKind(k).Select(o => new { key = o.Key, label = o.Label })),
    };
}
