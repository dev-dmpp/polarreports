// Intérprete de definiciones de informe (2026-12-04).
//
// LA REGLA QUE PROTEGE ESTO
// El nombre de un campo NUNCA se interpola en una consulta. Se resuelve contra un catálogo cerrado: si el campo
// no está en el catálogo, no se ejecuta y se dice por qué. Eso separa «un administrador elige campos» de «un
// administrador escribe SQL»: lo segundo leería la base entera, incluida la bitácora de otras áreas.
//
// El ejecutor no conoce EF ni la base: le pide las filas agrupadas a un `IReportSource` del host, y acá se
// aplican los parámetros, el orden, el tope y las columnas calculadas.
using System.Globalization;

namespace PolarDev.Reports.Engine;

public sealed class ReportRunner
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private readonly IReadOnlyDictionary<string, IReportSource> _sources;
    private readonly IReadOnlyList<ReportSource> _catalog;

    public ReportRunner(IEnumerable<IReportSource> sources, IEnumerable<ReportSource>? catalog = null)
    {
        var lista = sources.ToList();
        _sources = lista
            .GroupBy(s => s.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        // El catálogo es el de las fuentes registradas, salvo que el host pase uno explícito (útil para
        // validar definiciones sin registrar el ejecutor). No hay catálogo global en el paquete.
        _catalog = catalog?.ToList() ?? lista.Select(s => s.Source).ToList();
    }

    /// <summary>
    /// Ejecuta una definición ya validada. Si no es válida devuelve los errores en vez de adivinar.
    ///
    /// `context` trae los valores de los parámetros y lo que pone el servidor (hoy, actor, institución). Sin
    /// contexto se usan los valores por defecto de la definición: es el camino del informe programado y el de
    /// una llamada vieja que no manda nada, y por eso los dos tienen que dar el mismo resultado.
    /// </summary>
    public async Task<(ReportResult? Result, IReadOnlyList<string> Errors)> RunAsync(
        ReportDefinition definition, CancellationToken ct, ReportRunContext? context = null)
    {
        var errores = definition.Validate(_catalog).ToList();
        if (errores.Count > 0) return (null, errores);

        // Los huecos se resuelven UNA vez, acá: el resto del ejecutor trabaja con valores literales y no tiene
        // que saber que existen los parámetros.
        var (resuelta, faltantes) = ApplyParameters(definition, context ?? DefaultContext(definition));
        if (faltantes.Count > 0) return (null, faltantes);

        if (!_sources.TryGetValue(resuelta.Query.Source, out var source))
            return (null, [$"La fuente «{definition.Query.Source}» no tiene ejecutor."]);

        var filas = (await source.QueryAsync(resuelta, ct)).ToList();
        return (Result(resuelta, filas), []);
    }

    public static ReportRunContext DefaultContext(ReportDefinition definition, string? actor = null, string? institucion = null) =>
        new(new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase), actor, institucion, DateOnly.FromDateTime(DateTime.UtcNow));

    /// <summary>
    /// Devuelve la definición con los filtros ya resueltos, o los errores de los obligatorios que falten.
    /// Un valor enviado por el cliente con el nombre de una variable del sistema se ignora: el actor y la fecha
    /// no se negocian con el navegador.
    /// </summary>
    public static (ReportDefinition Definition, IReadOnlyList<string> Errors) ApplyParameters(
        ReportDefinition definition, ReportRunContext context)
    {
        var errores = new List<string>();
        var valores = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in definition.Parameters ?? [])
        {
            if (p is null) continue;
            var tieneValor = context.Values.TryGetValue(p.Key, out var enviado) && !string.IsNullOrWhiteSpace(enviado);
            var valor = tieneValor ? enviado : p.Default;
            if (string.IsNullOrWhiteSpace(valor))
            {
                if (p.Required) errores.Add($"Falta el valor del parámetro «{p.Label}».");
                continue;
            }
            // Una lista cerrada se respeta también al ejecutar: un valor que no está en las opciones se rechaza
            // con el motivo, en vez de filtrar por algo que el informe no ofrece y devolver cero filas.
            if (ReportDefinition.IsSelect(p))
            {
                var opciones = (p.Options ?? []).Where(o => !string.IsNullOrWhiteSpace(o)).ToList();
                var encontrado = opciones.FirstOrDefault(o => o.Equals(valor, StringComparison.OrdinalIgnoreCase));
                if (encontrado is null)
                {
                    errores.Add($"El valor «{valor}» no está entre las opciones de «{p.Label}».");
                    continue;
                }
                valor = encontrado;   // se normaliza a la opción declarada, no al texto que mandó el cliente
            }
            valores[p.Key] = valor;
        }
        if (errores.Count > 0) return (definition, errores);

        var resuelto = context with { Values = valores };
        var filtros = (definition.Query.Filter ?? [])
            .Select(f => f is null ? f! : f with { Value = resuelto.Resolve(f.Value) })
            .ToList();
        return (definition with { Query = definition.Query with { Filter = filtros } }, []);
    }


    private static ReportResult Result(ReportDefinition d, List<Dictionary<string, object?>> filas)
    {
        var orden = d.Query.OrderBy.FirstOrDefault();
        if (orden is not null)
        {
            var key = orden.Field;
            filas.Sort((a, b) => CompareValues(a.GetValueOrDefault(key), b.GetValueOrDefault(key)));
            if (orden.Desc) filas.Reverse();
        }
        var total = filas.Count;
        var truncado = total > d.Query.Limit;
        if (truncado) filas = filas.Take(d.Query.Limit).ToList();
        var columnas = d.Query.GroupBy.Concat(d.Query.Aggregate.Select(a => a.As)).ToList();

        // Columnas calculadas: se evalúan sobre la fila YA agrupada, en orden, así que una puede usar otra.
        // El tope de filas se aplica antes: una expresión no puede necesitar filas que no se van a devolver.
        foreach (var expresion in d.Query.Expressions ?? [])
        {
            if (expresion is null) continue;
            foreach (var fila in filas)
                fila[expresion.As] = ReportExpressionOps.Evaluate(expresion, fila);
            columnas.Add(expresion.As);
        }
        return new ReportResult(columnas, filas, total, truncado);
    }

    private static int CompareValues(object? a, object? b)
    {
        if (ReferenceEquals(a, b)) return 0;
        if (a is null) return -1;
        if (b is null) return 1;
        if (a is string sa && b is string sb) return string.Compare(sa, sb, StringComparison.Ordinal);
        if (a is IComparable comparable && a.GetType() == b.GetType()) return comparable.CompareTo(b);
        var na = decimal.TryParse(a.ToString(), NumberStyles.Number, Inv, out var da);
        var nb = decimal.TryParse(b.ToString(), NumberStyles.Number, Inv, out var db);
        if (na && nb) return da.CompareTo(db);
        return string.Compare(a.ToString(), b.ToString(), StringComparison.Ordinal);
    }
}
