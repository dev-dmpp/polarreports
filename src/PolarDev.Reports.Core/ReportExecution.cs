namespace PolarDev.Reports;

/// <summary>Una fila del resultado: las claves son las de `GroupBy` más las de `As` de cada agregado.</summary>
public sealed record ReportResult(IReadOnlyList<string> Columns, IReadOnlyList<Dictionary<string, object?>> Rows, int Total, bool Truncated);

/// <summary>
/// De dónde salen los datos de una fuente. El host lo implementa contra SU base o API; el motor solo le pide
/// filas ya filtradas y agrupadas, aplica el orden, el tope y las columnas calculadas, y arma el resultado.
/// </summary>
public interface IReportSource
{
    /// La clave con la que la definición nombra esta fuente ("documents", "audit", "archive", o la del host).
    string Key { get; }

    /// Ejecuta la consulta ya validada con filtros resueltos y devuelve las filas agrupadas, sin ordenar, sin
    /// limitar y sin columnas calculadas: esas tres cosas las hace el motor.
    Task<IReadOnlyList<Dictionary<string, object?>>> QueryAsync(ReportDefinition definition, CancellationToken ct);
}
