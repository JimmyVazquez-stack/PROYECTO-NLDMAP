using Microsoft.AspNetCore.Components;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Reports;

namespace NLDMAP.Server.Components.Pages.Admin.Reports.Review;

public partial class ReportReviewQueue
{
    [Inject] private ReportService Reports { get; set; } = default!;
    [Inject] private ILogger<ReportReviewQueue> Log { get; set; } = default!;
    private MapReviewStatus stage = MapReviewStatus.Unvalidated;
    private string search = "";
    private PageResult<ReportRow> result = new([], 0, 1, 20);
    [Inject] private ReviewModeration Moderation { get; set; } = default!;
    private ReviewDecision? selected;
    private bool correcting, publicationPreview;
    private bool loading;
    private string? loadError;
    private int version;

    protected override Task LoadAsync() => Refresh(1);

    private Task ChangeStage(MapReviewStatus status) => Refresh(1, status);

    private Task ChangeSearch(string value)
    {
        search = value ?? "";
        return Refresh(1);
    }

    private Task Refresh(int page) => Refresh(page, stage);

    private async Task Refresh(int page, MapReviewStatus requestedStage)
    {
        var request = ++version;
        loading = true;
        loadError = null;
        try
        {
            var rows = await Reports.GetReviewPageAsync(requestedStage, search, page);
            if (request == version)
            {
                stage = requestedStage;
                result = rows;
            }
        }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "Error al cargar la bandeja de reportes");
            if (request == version)
                loadError = "No se pudo cargar la bandeja de reportes.";
        }
        finally
        {
            if (request == version)
                loading = false;
        }
    }

    private Task Open(string id) => RunAsync(async () =>
    {
        selected = await Moderation.OpenAsync(id);
    });

    private Task SendCorrections((string Reason, string[] Fields) input) => RunAsync(async () =>
    {
        await Moderation.RequestAsync(selected!, input.Reason, input.Fields);
        Close();
        await Refresh(result.Page);
    }, "Solicitud de correcciones enviada.");

    private Task ValidateContent(string[] approvedSections) => RunAsync(async () =>
    {
        var folio = selected!.Report.Id;
        await Moderation.ValidateAsync(selected, approvedSections);
        selected = await Moderation.OpenAsync(folio);
        correcting = false;
        publicationPreview = selected.Validated && !selected.Published;
        await Refresh(result.Page);
    }, "Contenido validado.");

    private Task SavePublication((PublicationContent Content, string? Reason) fields)
    {
        var report = selected!;
        return RunAsync(async () =>
        {
            if (report.Published)
                await Moderation.UpdatePublicationAsync(report, fields.Content, fields.Reason);
            else
                await Moderation.PublishAsync(report, fields.Content);

            Close();
            await ChangeStage(MapReviewStatus.Published);
        }, report.Published ? "Ficha pública actualizada." : "Ficha publicada.");
    }

    private void Close()
    {
        correcting = publicationPreview = false;
        selected = null;
    }
}
