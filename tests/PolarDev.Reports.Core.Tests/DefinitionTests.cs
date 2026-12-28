using PolarDev.Reports;

namespace PolarDev.Reports.Core.Tests;

public sealed class DefinitionTests
{
    private static readonly ReportSource[] TestCatalog =
    [
        new("documents", "Documentos",
        [
            new("documentType", "Tipo", ReportFieldKind.Text),
            new("createdAt", "Fecha", ReportFieldKind.Date),
            new("status", "Estado", ReportFieldKind.Text),
        ]),
    ];

    private static ReportDefinition Definition(
        IReadOnlyList<ReportParameter>? parameters = null,
        IReadOnlyList<ReportFilterSpec>? filters = null,
        ReportScheduleSpec? schedule = null) =>
        new("clave", "Informe",
            new ReportQuerySpec("documents", [new ReportAggregateSpec("count", null, "total")], ["documentType"],
                filters ?? [], [], 100),
            new ReportViewSpec("table", [new ReportColumnView("documentType", "Tipo"), new ReportColumnView("total", "Total")]),
            Schedule: schedule,
            Parameters: parameters);

    [Fact]
    public void Undeclared_hole_is_rejected()
    {
        var definition = Definition(filters: [new ReportFilterSpec("documentType", "eq", "{{tipo}}")]);
        Assert.Contains(definition.Validate(TestCatalog), e => e.Contains("{{tipo}}"));
    }

    [Fact]
    public void Declared_hole_and_system_variables_are_accepted()
    {
        var definition = Definition(
            parameters: [new ReportParameter("desde", "Desde", "date", "2026-01-01")],
            filters: [new ReportFilterSpec("createdAt", "between", "{{desde}},{{hoy}}")]);
        Assert.Empty(definition.Validate(TestCatalog));
    }

    [Fact]
    public void Order_by_a_computed_column_is_accepted()
    {
        var definition = Definition() with
        {
            Query = new ReportQuerySpec("documents",
                [new ReportAggregateSpec("count", null, "total")], ["documentType"], [], [new ReportOrderSpec("doble", false)], 100,
                [new ReportExpression("doble", "multiply", ReportOperand.Column("total"), ReportOperand.Constant(2))]),
        };
        Assert.Empty(definition.Validate(TestCatalog));
    }

    [Fact]
    public void Scheduled_report_needs_default_for_required_parameter()
    {
        var definition = Definition(
            parameters: [new ReportParameter("desde", "Desde", "date", null, Required: true)],
            schedule: new ReportScheduleSpec("daily", 6));
        Assert.Contains(definition.Validate(TestCatalog), e => e.Contains("valor por defecto"));
    }

    [Fact]
    public void Template_resolves_holes()
    {
        Assert.Equal("2026-12-27", ReportTemplate.Resolve("{{hoy}}", _ => "2026-12-27"));
        Assert.Equal(["a", "b"], ReportTemplate.Holes("{{a}} y {{b}} y {{a}}"));
    }

    [Fact]
    public void Expression_returns_null_on_division_by_zero()
    {
        var e = new ReportExpression("x", "divide", ReportOperand.Column("a"), ReportOperand.Column("b"));
        var row = new Dictionary<string, object?> { ["a"] = 10m, ["b"] = 0m };
        Assert.Null(ReportExpressionOps.Evaluate(e, row));
    }

    [Fact]
    public void Cell_rule_picks_the_first_matching_tone()
    {
        var reglas = new[]
        {
            new ReportCellRule("gt", 100m, "danger"),
            new ReportCellRule("gt", 50m, "warning"),
        };
        Assert.Equal("danger", ReportCellRules.ToneFor(reglas, 150));
        Assert.Equal("warning", ReportCellRules.ToneFor(reglas, 75));
        Assert.Null(ReportCellRules.ToneFor(reglas, 10));
    }

    [Fact]
    public void Closed_lists_are_complete()
    {
        Assert.True(ReportParameterKind.IsValid("select"));
        Assert.True(ReportColumnFormat.IsValid("integer"));
        Assert.Contains(ReportExpressionOps.All, o => o.Key == "subtract");
        Assert.DoesNotContain(ReportCellRules.Comparisons, c => c.Key == "between");
        Assert.DoesNotContain(Ops.ForKind(ReportFieldKind.Text), o => o.Key == "between");
        Assert.Contains(Ops.ForKind(ReportFieldKind.Date), o => o.Key == "between");
    }

    [Fact]
    public void Catalog_helpers_resolve_only_host_sources()
    {
        var sources = new[]
        {
            new ReportSource("ventas", "Ventas",
                [new ReportField("sucursal", "Sucursal", ReportFieldKind.Text),
                 new ReportField("total", "Total", ReportFieldKind.Number)]),
        };
        Assert.Equal("ventas", ReportCatalog.FindSource(sources, "VENTAS")!.Key);
        Assert.NotNull(ReportCatalog.FindField(sources, "ventas", "total"));
        Assert.Null(ReportCatalog.FindField(sources, "ventas", "secret"));
        Assert.True(ReportCatalog.AllowsIn(sources, "ventas", "total", ReportAggregate.Sum));
        Assert.False(ReportCatalog.AllowsIn(sources, "ventas", "sucursal", ReportAggregate.Sum));
        var json = System.Text.Json.JsonSerializer.Serialize(ReportCatalog.ForClient(sources));
        Assert.Contains("ventas", json);
    }
}
