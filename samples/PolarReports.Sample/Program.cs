using PolarDev.Reports;
using PolarDev.Reports.Engine;
using PolarDev.Reports.Export;

// Sample de PolarReports sin base de datos: una fuente en memoria, una definición con parámetro, una columna
// calculada, formato y color, y los cinco formatos de salida.
var salida = Path.GetFullPath(args.Length > 0 ? args[0] : "sample-output");
Directory.CreateDirectory(salida);

var fuente = new VentasSource();
var definicion = new ReportDefinition(
    "ventas-por-sucursal", "Ventas por sucursal",
    new ReportQuerySpec(
        "ventas",
        [new ReportAggregateSpec("sum", "ingresos", "ingresos"), new ReportAggregateSpec("sum", "egresos", "egresos")],
        ["sucursal"],
        [new ReportFilterSpec("sucursal", "eq", "{{sucursal}}")],
        [new ReportOrderSpec("saldo", false)],
        100,
        [new ReportExpression("saldo", "subtract", ReportOperand.Column("ingresos"), ReportOperand.Column("egresos"))]),
    new ReportViewSpec("table",
        [
            new ReportColumnView("sucursal", "Sucursal"),
            new ReportColumnView("ingresos", "Ingresos", ReportColumnFormat.Number),
            new ReportColumnView("egresos", "Egresos", ReportColumnFormat.Number),
            new ReportColumnView("saldo", "Saldo", ReportColumnFormat.Number,
                [new ReportCellRule("lt", 0, "danger")]),
        ],
        Letterhead: new ReportLetterhead("Dirección de Finanzas", "Generado el {{hoy}} por {{actor}}"),
        Bands: new ReportBands("Se detalla el resultado del período por sucursal.", "Firma: ____________________")),
    Parameters: [new ReportParameter("sucursal", "Sucursal", "select", "Centro", true, ["Centro", "Este", "Oeste"])]);

var runner = new ReportRunner([fuente]);
var contexto = new ReportRunContext(
    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { ["sucursal"] = "Centro" },
    "demo", "Institución de ejemplo", DateOnly.FromDateTime(DateTime.UtcNow));
var (resultado, errores) = await runner.RunAsync(definicion, CancellationToken.None, contexto);
if (errores.Count > 0 || resultado is null)
{
    Console.Error.WriteLine("No se pudo generar el informe: " + string.Join(" ", errores));
    return 1;
}

var encabezados = ReportExport.Headers(definicion, resultado.Columns);
var filas = resultado.Rows
    .Select(r => (IReadOnlyList<object?>)resultado.Columns.Select(c => (object?)r.GetValueOrDefault(c)).ToList())
    .ToList();

foreach (var formato in new[] { "csv", "pdf", "xlsx", "html", "json" })
{
    var archivo = ReportExport.Render("ventas-por-sucursal", definicion.Name, encabezados, filas, formato,
        "Institución de ejemplo", ReportExport.Formats(definicion, resultado.Columns), definicion.View.Letterhead,
        "demo", ReportExport.Rules(definicion, resultado.Columns), definicion.View.Bands);
    var ruta = Path.Combine(salida, $"ventas-por-sucursal.{archivo.FileExtension}");
    await File.WriteAllBytesAsync(ruta, archivo.Content);
    Console.WriteLine($"escrito: {ruta}");
}

return 0;

/// <summary>Una fuente de ejemplo en memoria. En un host real, `QueryAsync` consulta la base o la API.</summary>
internal sealed class VentasSource : IReportSource
{
    private sealed record Venta(string Sucursal, decimal Ingresos, decimal Egresos);

    private static readonly Venta[] Datos =
    [
        new("Centro", 12000m, 8000m),
        new("Centro", 5000m, 9000m),
        new("Este", 9000m, 4000m),
        new("Oeste", 7000m, 7000m),
    ];

    public ReportSource Source { get; } = new(
        "ventas", "Ventas",
        [
            new ReportField("sucursal", "Sucursal", ReportFieldKind.Text),
            new ReportField("ingresos", "Ingresos", ReportFieldKind.Number),
            new ReportField("egresos", "Egresos", ReportFieldKind.Number),
        ]);

    public Task<IReadOnlyList<Dictionary<string, object?>>> QueryAsync(ReportDefinition definition, CancellationToken ct)
    {
        var filas = Datos.AsEnumerable();
        foreach (var filtro in definition.Query.Filter.Where(f => f.Field.Equals("sucursal", StringComparison.OrdinalIgnoreCase)))
            filas = filas.Where(v => string.Equals(v.Sucursal, filtro.Value, StringComparison.OrdinalIgnoreCase));

        var resultado = new List<Dictionary<string, object?>>();
        foreach (var grupo in filas.GroupBy(v => v.Sucursal))
        {
            var fila = new Dictionary<string, object?>();
            if (definition.Query.GroupBy.Any(g => g.Equals("sucursal", StringComparison.OrdinalIgnoreCase)))
                fila["sucursal"] = grupo.Key;
            foreach (var agregado in definition.Query.Aggregate)
            {
                var valores = agregado.Field?.ToLowerInvariant() switch
                {
                    "ingresos" => grupo.Select(v => v.Ingresos),
                    "egresos" => grupo.Select(v => v.Egresos),
                    _ => Enumerable.Empty<decimal>(),
                };
                fila[agregado.As] = agregado.Fn.ToLowerInvariant() switch
                {
                    "count" => grupo.Count(),
                    "sum" => valores.Sum(),
                    "average" => valores.Any() ? valores.Average() : 0m,
                    "min" => valores.Any() ? valores.Min() : 0m,
                    "max" => valores.Any() ? valores.Max() : 0m,
                    _ => 0m,
                };
            }
            resultado.Add(fila);
        }
        return Task.FromResult<IReadOnlyList<Dictionary<string, object?>>>(resultado);
    }
}
