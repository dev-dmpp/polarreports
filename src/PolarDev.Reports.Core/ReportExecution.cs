namespace PolarDev.Reports;

/// <summary>Una fila del resultado: las claves son las de `GroupBy` más las de `As` de cada agregado.</summary>
public sealed record ReportResult(IReadOnlyList<string> Columns, IReadOnlyList<Dictionary<string, object?>> Rows, int Total, bool Truncated);

/// <summary>
/// De dónde salen los datos de una fuente. El host lo implementa contra SU base o API; el motor solo le pide
/// filas ya filtradas y agrupadas, aplica el orden, el tope y las columnas calculadas, y arma el resultado.
/// </summary>
public interface IReportSource
{
    /// La fuente declarada por el host: clave, etiqueta y campos de la lista blanca. El motor valida la
    /// definición contra estas fuentes, así que un host puede tener las suyas sin tocar el paquete.
    ReportSource Source { get; }

    /// La clave con la que la definición nombra esta fuente (atajo de `Source.Key`).
    string Key => Source.Key;

    /// Ejecuta la consulta ya validada con filtros resueltos y devuelve las filas agrupadas, sin ordenar, sin
    /// limitar y sin columnas calculadas: esas tres cosas las hace el motor.
    Task<IReadOnlyList<Dictionary<string, object?>>> QueryAsync(ReportDefinition definition, CancellationToken ct);
}
