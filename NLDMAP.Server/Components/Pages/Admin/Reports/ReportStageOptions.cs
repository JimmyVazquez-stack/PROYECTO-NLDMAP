using NLDMAP.Application.Reports;

namespace NLDMAP.Server.Components.Pages.Admin.Reports;

internal sealed record ReportStageOption(MapReviewStatus Value, string Label, string CssClass);

internal static class ReportStageOptions
{
    internal static IReadOnlyList<ReportStageOption> All { get; } =
    [
        new(MapReviewStatus.Unvalidated, "Sin validación", "report-state-unvalidated"),
        new(MapReviewStatus.Reviewed, "Revisado", "report-state-reviewed"),
        new(MapReviewStatus.Validated, "Validado", "report-state-validated"),
        new(MapReviewStatus.Published, "Publicado", "report-state-published")
    ];

    internal static ReportStageOption For(MapReviewStatus status) => All.First(option => option.Value == status);
}
