// Catálogo de campos y fuentes para el constructor de informes (2026-12-04).
//
// POR QUÉ EXISTE
// Los cinco informes del producto estaban escritos en C#: para tener un sexto había que programar. Un
// administrador no programa, y un producto que necesita un desarrollador cada vez que la institución pide
// «documentos por responsable y estado» no es un gestor documental, es un encargo.
//
// QUÉ SE COPIA, Y DE DÓNDE
//   - **Metabase**: una consulta es `source-table` + `aggregation` + `breakout` + `filter` + `order-by` + `limit`.
//     Es el modelo más cercano a lo que hace falta, y no tiene bandas ni sub-reportes: eso es JasperReports.
//   - **ToolJet**: la CONSULTA y la VISTA están separadas. El mismo resultado alimenta una tabla o un gráfico
//     sin volver a consultar.
//   - **JasperReports**: se toma la idea de definición versionada y publicada; se DESCARTA el `.jrxml`, las
//     bandas, las expresiones y los sub-reportes. Nadie de la institución va a aprender ese formato.
//
// LA REGLA QUE NO SE ROMPE
// El `source` y el `field` de una definición se resuelven contra ESTE catálogo, por nombre. Nunca se
// interpola texto en una consulta: un campo que no está aquí no se ejecuta, y no hay editor de SQL -- quien
// escribe SQL puede leer toda la base, incluida la bitácora de otras áreas.
namespace PolarDev.Reports;

/// <summary>Tipo de valor de un campo. Decide qué operaciones y qué agregados tienen sentido.</summary>
public enum ReportFieldKind { Text, Number, Date, Boolean }

/// <summary>Cómo se puede agregar un campo. `Count` vale para cualquiera; `Sum`/`Avg` solo para números.</summary>
public enum ReportAggregate { Count, Sum, Average, Min, Max }

/// <summary>
/// Un campo elegible: su nombre en la definición, su etiqueta y de dónde sale.
/// `Source` es la ruta real en la consulta -- para un metadato es `metadata:{clave}`.
/// </summary>
public sealed record ReportField(
    string Key,
    string Label,
    ReportFieldKind Kind,
    bool Groupable = true,
    bool Filterable = true,
    bool Aggregatable = true);

/// <summary>
/// Una fuente de datos. Es una lista blanca cerrada: lo que no está aquí no se puede consultar, y por eso
/// una definición guardada no puede convertirse en una puerta a tablas que el usuario no debería ver.
/// </summary>
public sealed record ReportSource(string Key, string Label, IReadOnlyList<ReportField> Fields);

/// <summary>
/// El catálogo. Es código, no una tabla, a propósito: agregar una fuente es una decisión de producto
/// revisada, no una fila que alguien inserta desde la interfaz.
///
/// Los campos corresponden a columnas que existen de verdad en `DocumentEntity`. Se dejan fuera a propósito
/// los internos (`Sha256`, `VersionId`, `BlobKey`) y los que exponen almacenamiento: un informe no es una
/// herramienta de infraestructura.
/// </summary>
public static class ReportCatalog
{
    private static readonly ReportField[] DocumentFields =
    [
        new("number", "Número", ReportFieldKind.Text),
        new("title", "Título", ReportFieldKind.Text),
        new("documentType", "Tipo documental", ReportFieldKind.Text),
        new("status", "Estado", ReportFieldKind.Text),
        new("assignee", "Responsable", ReportFieldKind.Text),
        new("createdBy", "Registrado por", ReportFieldKind.Text),
        new("fileName", "Nombre del archivo", ReportFieldKind.Text),
        new("contentType", "Formato", ReportFieldKind.Text),
        new("year", "Año de recepción", ReportFieldKind.Number),
        new("month", "Mes de recepción", ReportFieldKind.Number),
        new("receivedOn", "Fecha de recepción", ReportFieldKind.Date),
        new("dueOn", "Fecha de vencimiento", ReportFieldKind.Date),
        new("createdAt", "Fecha de registro", ReportFieldKind.Date),
        new("sizeBytes", "Tamaño", ReportFieldKind.Number, Filterable: false),
        new("hasMetadata", "Tiene metadatos", ReportFieldKind.Boolean, Groupable: true),
        // Derivados: no son columnas, se calculan. Están aquí porque son las preguntas que la institución
        // hace de verdad («cuántos vencidos», «cuántos anulados»), y sin ellos el constructor obligaría a
        // cruzar fechas a mano en una hoja de cálculo.
        new("isVoided", "Anulado", ReportFieldKind.Boolean),
        new("isOverdue", "Vencido", ReportFieldKind.Boolean),
        new("isDestroyed", "Destruido", ReportFieldKind.Boolean),
        new("isLegalHold", "Retenido legalmente", ReportFieldKind.Boolean),
    ];

    private static readonly ReportField[] AuditFields =
    [
        new("occurredAt", "Fecha", ReportFieldKind.Date),
        new("actor", "Persona", ReportFieldKind.Text),
        new("actorRole", "Rol", ReportFieldKind.Text),
        new("action", "Acción", ReportFieldKind.Text),
        new("category", "Categoría", ReportFieldKind.Text),
        new("outcome", "Resultado", ReportFieldKind.Text),
        new("ipAddress", "Dirección IP", ReportFieldKind.Text),
        new("entityType", "Tipo de objeto", ReportFieldKind.Text),
    ];

    private static readonly ReportField[] ArchiveFields =
    [
        new("year", "Año de la caja", ReportFieldKind.Number),
        new("locationLabel", "Ubicación", ReportFieldKind.Text),
        new("folderCount", "Carpetas", ReportFieldKind.Number),
        new("code", "Código de caja", ReportFieldKind.Text),
    ];

    /// <summary>Las fuentes disponibles. `metadata` es la única que se resuelve en tiempo de consulta: sus
    /// campos dependen del esquema publicado de cada tipo documental.</summary>
    public static readonly IReadOnlyList<ReportSource> Sources =
    [
        new("documents", "Documentos", DocumentFields),
        new("audit", "Bitácora de auditoría", AuditFields),
        new("archive", "Archivo físico", ArchiveFields),
    ];

    public static ReportSource? Source(string key) => FindSource(Sources, key);

    public static ReportSource? FindSource(IEnumerable<ReportSource> sources, string key) =>
        sources.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    public static ReportField? Field(string sourceKey, string fieldKey) => FindField(Sources, sourceKey, fieldKey);

    public static ReportField? FindField(IEnumerable<ReportSource> sources, string sourceKey, string fieldKey)
    {
        var source = FindSource(sources, sourceKey);
        if (source is null) return null;
        // Un campo `metadata:clave` no está en la lista fija: se valida contra el esquema en tiempo de
        // ejecución (`ReportRunner`). Aquí solo se acepta la forma.
        if (fieldKey.StartsWith("metadata:", StringComparison.OrdinalIgnoreCase)) return null;
        return source.Fields.FirstOrDefault(x => x.Key.Equals(fieldKey, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Si el campo admite este agregado. Es la validación que impide «sumar el título».
    /// </summary>
    public static bool Allows(string sourceKey, string fieldKey, ReportAggregate fn) =>
        AllowsIn(Sources, sourceKey, fieldKey, fn);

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

    /// <summary>
    /// Las listas de valores que el constructor puede ofrecer para un dato de tipo lista. Es una lista cerrada
    /// de ORÍGENES (de dónde salen los valores), no de valores: así el administrador elige «tipos documentales
    /// activos» en vez de copiarlos a mano, y el informe guarda la lista resultante -- congelada con la versión,
    /// para que un informe publicado siga dando lo mismo aunque el catálogo cambie después.
    /// </summary>
    public static readonly IReadOnlyList<(string Key, string Label)> OptionSources =
    [
        ("documentTypes", "Tipos documentales activos"),
        ("statuses", "Estados de un documento"),
    ];

    /// <summary>Los valores de un origen de lista. `statuses` es fijo (son los estados del producto); el resto
    /// los resuelve el llamador, que es quien tiene acceso a los ajustes.</summary>
    public static IReadOnlyList<string> StatusOptions => ["Vigente", "Anulado", "Destruido", "Retenido legalmente"];

    /// <summary>Catálogo en la forma que consume la pantalla: sin exponer la estructura interna.</summary>
    public static object ForClient(IEnumerable<ReportSource>? sources = null) => (sources ?? Sources).Select(s => new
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
            // Los operadores de ESTE campo, para que la pantalla no ofrezca «contiene» sobre una fecha. Se
            // calculan acá y no en el cliente: la lista cerrada vive en un solo lugar (`Ops.ForKind`).
            ops = Ops.ForKind(f.Kind).Select(o => new { key = o.Key, label = o.Label }),
        }),
    });

    /// <summary>Los orígenes de lista, para el selector del constructor.</summary>
    public static object OptionSourcesForClient() => OptionSources.Select(o => new { key = o.Key, label = o.Label });

    /// <summary>
    /// Las listas cerradas que la pantalla necesita para dibujar sus selectores: tipos de dato, formatos de
    /// columna, operadores por tipo de campo y orígenes de lista. Se mandan al cliente en vez de que cada
    /// `<option>` se escriba a mano: agregar un valor es un cambio en UN archivo de C#, y la pantalla lo muestra.
    /// </summary>
    public static object ChoicesForClient() => new
    {
        parameterKinds = ReportParameterKind.All.Select(k => new { key = k.Key, label = k.Label }),
        expressionOps = ReportExpressionOps.All.Select(o => new { key = o.Key, label = o.Label }),
        cellTones = ReportCellRules.Tones.Select(t => new { key = t.Key, label = t.Label }),
        cellComparisons = ReportCellRules.Comparisons.Select(c => new { key = c.Key, label = c.Label }),
        columnFormats = ReportColumnFormat.All.Select(f => new { key = f.Key, label = f.Label }),
        optionSources = OptionSources.Select(o => new { key = o.Key, label = o.Label }),
        operatorsByKind = Enum.GetValues<ReportFieldKind>().ToDictionary(
            k => k.ToString().ToLowerInvariant(),
            k => Ops.ForKind(k).Select(o => new { key = o.Key, label = o.Label })),
    };
}
