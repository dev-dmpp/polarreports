namespace PolarDev.Reports;

/// <summary>Resumen de una definición guardada: lo que la lista de informes necesita, sin la definición entera.</summary>
public sealed record ReportSummary(Guid Id, string Key, string Name, int Version, bool Published, int Revision,
    DateTimeOffset? UpdatedAt, ReportScheduleSpec? Schedule = null);

/// <summary>
/// Persistencia de definiciones. El host la implementa contra su base; el paquete ASP.NET Core solo usa este
/// contrato. El resto (tablas, versionado, auditoría) es del host.
/// </summary>
public interface IReportStore
{
    Task<IReadOnlyList<ReportSummary>> ListAsync(bool incluirBorradores, CancellationToken ct);
    Task<ReportDefinition?> GetAsync(string key, int? version, CancellationToken ct);
    Task<(ReportSummary? Summary, IReadOnlyList<string> Errors)> SaveAsync(
        string key, ReportDefinition definition, bool publicar, string actor, CancellationToken ct);
    Task<bool> DeleteDraftAsync(string key, CancellationToken ct);
}
