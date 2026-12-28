using PolarDev.Reports;
using PolarDev.Reports.Engine;

namespace PolarDev.Reports.Core.Tests;

public sealed class EngineTests
{
    private sealed class FakeSource(string key, IReadOnlyList<Dictionary<string, object?>> rows, Action<ReportDefinition>? seen = null)
        : IReportSource
    {
        public ReportSource Source { get; } = new(key, key, [new ReportField("documentType", "Tipo", ReportFieldKind.Text)]);
        public ReportDefinition? Last { get; private set; }
        public Task<IReadOnlyList<Dictionary<string, object?>>> QueryAsync(ReportDefinition definition, CancellationToken ct)
        {
            Last = definition;
            seen?.Invoke(definition);
            return Task.FromResult(rows);
        }
    }

    private static ReportDefinition Definition(
        string source = "documents",
        IReadOnlyList<ReportFilterSpec>? filters = null,
        IReadOnlyList<ReportOrderSpec>? order = null,
        int limit = 100,
        IReadOnlyList<ReportExpression>? expressions = null,
        IReadOnlyList<ReportParameter>? parameters = null) =>
        new("clave", "Informe",
            new ReportQuerySpec(source,
                [new ReportAggregateSpec("count", null, "total")],
                ["documentType"],
                filters ?? [],
                order ?? [],
                limit,
                expressions),
            new ReportViewSpec("table", [new ReportColumnView("documentType", "Tipo"), new ReportColumnView("total", "Total")]),
            Parameters: parameters);

    private static IReadOnlyList<Dictionary<string, object?>> Rows() =>
    [
        new() { ["documentType"] = "Oficio", ["total"] = 1 },
        new() { ["documentType"] = "Resolución", ["total"] = 3 },
        new() { ["documentType"] = "Memorando", ["total"] = 2 },
    ];

    [Fact]
    public async Task Orders_limits_and_marks_truncated()
    {
        var source = new FakeSource("documents", Rows());
        var runner = new ReportRunner([source]);
        var (result, errors) = await runner.RunAsync(
            Definition(order: [new ReportOrderSpec("total", true)], limit: 2), CancellationToken.None);

        Assert.Empty(errors);
        Assert.NotNull(result);
        Assert.Equal(2, result!.Rows.Count);
        Assert.Equal("Resolución", result.Rows[0]["documentType"]);
        Assert.Equal(3, result.Total);
        Assert.True(result.Truncated);
    }

    [Fact]
    public async Task Applies_computed_columns_after_grouping()
    {
        var source = new FakeSource("documents", Rows());
        var runner = new ReportRunner([source]);
        var definition = Definition(
            order: [new ReportOrderSpec("total", false)],
            expressions: [new ReportExpression("doble", "multiply", ReportOperand.Column("total"), ReportOperand.Constant(2))]);

        var (result, errors) = await runner.RunAsync(definition, CancellationToken.None);

        Assert.Empty(errors);
        Assert.Contains("doble", result!.Columns);
        Assert.All(result.Rows, r => Assert.Equal(Convert.ToDecimal(r["total"]) * 2m, Convert.ToDecimal(r["doble"])));
    }

    [Fact]
    public async Task Resolves_parameters_before_calling_the_source()
    {
        var source = new FakeSource("documents", Rows());
        var runner = new ReportRunner([source]);
        var definition = Definition(
            parameters: [new ReportParameter("tipo", "Tipo", "text", "Oficio")],
            filters: [new ReportFilterSpec("documentType", "eq", "{{tipo}}")]);

        var context = new ReportRunContext(
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { ["tipo"] = "Resolución" },
            null, null, new DateOnly(2026, 12, 27));
        var (_, errors) = await runner.RunAsync(definition, CancellationToken.None, context);

        Assert.Empty(errors);
        Assert.Equal("Resolución", source.Last!.Query.Filter[0].Value);
    }

    [Fact]
    public async Task Required_parameter_missing_stops_before_the_source()
    {
        var source = new FakeSource("documents", Rows());
        var runner = new ReportRunner([source]);
        var definition = Definition(
            parameters: [new ReportParameter("tipo", "Tipo", "text", null, Required: true)],
            filters: [new ReportFilterSpec("documentType", "eq", "{{tipo}}")]);

        var (result, errors) = await runner.RunAsync(definition, CancellationToken.None);

        Assert.Null(result);
        Assert.Contains(errors, e => e.Contains("Tipo"));
        Assert.Null(source.Last);
    }

    [Fact]
    public async Task Unknown_source_reports_a_clear_error()
    {
        // El catálogo existe pero el host no registró ninguna fuente: el error es de ejecución, no de validación.
        var runnerSinFuente = new ReportRunner([], [new ReportSource("documents", "Documentos",
            [new ReportField("documentType", "Tipo", ReportFieldKind.Text)])]);
        var (result, errors) = await runnerSinFuente.RunAsync(Definition(), CancellationToken.None);

        Assert.Null(result);
        Assert.Contains(errors, e => e.Contains("no tiene ejecutor"));
    }
}
