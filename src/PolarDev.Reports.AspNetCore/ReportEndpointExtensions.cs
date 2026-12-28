using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using PolarDev.Reports.Engine;
using PolarDev.Reports.Export;

namespace PolarDev.Reports.AspNetCore;

/// <summary>Endpoints genéricos de informes sobre ASP.NET Core. El host registra el almacén y el ejecutor.</summary>
public static class ReportEndpointExtensions
{
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder routes, ReportEndpointOptions? options = null)
    {
        options ??= new ReportEndpointOptions();

        RouteHandlerBuilder Apply(Func<RouteHandlerBuilder, RouteHandlerBuilder>? configure, RouteHandlerBuilder builder) =>
            configure is null ? builder.RequireAuthorization() : configure(builder);

        async Task<ReportRunContext> ContextFrom(HttpContext ctx, CancellationToken ct) =>
            new(
                ctx.Request.Query.ToDictionary(q => q.Key, q => (string?)q.Value.ToString(), StringComparer.OrdinalIgnoreCase),
                ctx.User.Identity?.Name,
                options.InstitutionAsync is null ? null : await options.InstitutionAsync(ctx, ct),
                DateOnly.FromDateTime(DateTime.UtcNow));

        IReportStore Store(HttpContext ctx) => ctx.RequestServices.GetRequiredService<IReportStore>();
        ReportRunner Runner(HttpContext ctx) => ctx.RequestServices.GetRequiredService<ReportRunner>();

        Apply(options.AuthorizeRead, routes.MapGet("/api/reports/catalog",
            () => Results.Ok(ReportCatalog.ForClient(options.Catalog ?? []))));
        Apply(options.AuthorizeRead, routes.MapGet("/api/reports/variables",
            () => Results.Ok(ReportVariables.All.Select(v => new
            {
                key = v.Key,
                label = v.Label,
                kind = v.Kind,
                description = v.Description,
            }))));
        Apply(options.AuthorizeRead, routes.MapGet("/api/reports/option-sources",
            () => Results.Ok(ReportCatalog.OptionSourcesForClient(options.OptionSources ?? []))));
        Apply(options.AuthorizeRead, routes.MapGet("/api/reports/choices",
            () => Results.Ok(ReportCatalog.ChoicesForClient(options.OptionSources))));
        Apply(options.AuthorizeRead, routes.MapGet("/api/reports/options/{source}",
            async (string source, HttpContext ctx, CancellationToken ct) =>
            {
                var valores = options.OptionValues is null ? null : await options.OptionValues(ctx, source, ct);
                return valores is null
                    ? Results.BadRequest(new { errors = new[] { $"El origen de lista «{source}» no existe." } })
                    : Results.Ok(new { source, options = valores });
            }));

        Apply(options.AuthorizeRead, routes.MapGet("/api/reports/definitions",
            async (bool? drafts, HttpContext ctx, CancellationToken ct) =>
                Results.Ok(await Store(ctx).ListAsync(drafts == true, ct))));
        Apply(options.AuthorizeRead, routes.MapGet("/api/reports/definitions/{key}",
            async (string key, int? version, HttpContext ctx, CancellationToken ct) =>
                await Store(ctx).GetAsync(key, version, ct) is { } def ? Results.Ok(def) : Results.NotFound()));
        Apply(options.AuthorizeWrite, routes.MapPut("/api/reports/definitions/{key}",
            async (string key, ReportDefinition def, bool? publish, HttpContext ctx, CancellationToken ct) =>
            {
                // Se valida contra el catálogo del host antes de guardar: una definición que pide un campo que
                // no existe se rechaza con 400 aquí y no llega al almacén.
                if (options.Catalog is not null)
                {
                    var errores = def.Validate(options.Catalog);
                    if (errores.Count > 0) return Results.BadRequest(new { errors = errores });
                }
                var actor = ctx.User.Identity?.Name ?? "desconocido";
                var (summary, errors) = await Store(ctx).SaveAsync(key, def, publish == true, actor, ct);
                return errors.Count > 0 ? Results.BadRequest(new { errors }) : Results.Ok(summary);
            }));
        Apply(options.AuthorizeWrite, routes.MapDelete("/api/reports/definitions/{key}",
            async (string key, HttpContext ctx, CancellationToken ct) =>
                await Store(ctx).DeleteDraftAsync(key, ct) ? Results.NoContent()
                    : Results.BadRequest(new { errors = new[] { "No hay un borrador de ese informe. Una versión publicada no se borra: se publica otra." } })));

        Apply(options.AuthorizeRun, routes.MapGet("/api/reports/definitions/{key}/run",
            async (string key, int? version, HttpContext ctx, CancellationToken ct) =>
            {
                var def = await Store(ctx).GetAsync(key, version, ct);
                if (def is null) return Results.NotFound();
                if (options.SourceDenied is not null && await options.SourceDenied(ctx, def.Query.Source, ct) is { } denied) return denied;
                var (result, errors) = await Runner(ctx).RunAsync(def, ct, await ContextFrom(ctx, ct));
                return errors.Count > 0 ? Results.BadRequest(new { errors }) : Results.Ok(result);
            }));

        Apply(options.AuthorizeRun, routes.MapGet("/api/reports/definitions/{key}/export",
            async (string key, int? version, string? format, HttpContext ctx, CancellationToken ct) =>
            {
                var def = await Store(ctx).GetAsync(key, version, ct);
                if (def is null) return Results.NotFound();
                if (options.SourceDenied is not null && await options.SourceDenied(ctx, def.Query.Source, ct) is { } denied) return denied;
                var (result, errors) = await Runner(ctx).RunAsync(def, ct, await ContextFrom(ctx, ct));
                if (errors.Count > 0 || result is null) return Results.BadRequest(new { errors });
                var rows = result.Rows.Select(r => (IReadOnlyList<object?>)result.Columns.Select(c => (object?)r.GetValueOrDefault(c)).ToList()).ToList();
                var file = ReportExport.Render(key, def.Name, ReportExport.Headers(def, result.Columns), rows, format,
                    options.InstitutionAsync is null ? null : await options.InstitutionAsync(ctx, ct),
                    ReportExport.Formats(def, result.Columns), def.View?.Letterhead, ctx.User.Identity?.Name,
                    ReportExport.Rules(def, result.Columns), def.View?.Bands);
                return Results.File(file.Content, file.ContentType, file.FileName);
            }));

        Apply(options.AuthorizeRun, routes.MapPost("/api/reports/preview",
            async (ReportDefinition def, HttpContext ctx, CancellationToken ct) =>
            {
                if (options.SourceDenied is not null && await options.SourceDenied(ctx, def.Query.Source, ct) is { } denied) return denied;
                var (result, errors) = await Runner(ctx).RunAsync(def, ct, await ContextFrom(ctx, ct));
                return errors.Count > 0 ? Results.BadRequest(new { errors }) : Results.Ok(result);
            }));

        return routes;
    }
}
