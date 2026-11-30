using Microsoft.AspNetCore.Components;
using MudBlazor;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Reports;
using NLDMAP.Infrastructure.Reports;

namespace NLDMAP.Server.Components.Pages.Reports.Review;

public partial class ReportReviewQueue
{
    [Inject] private ReportService Reports { get; set; } = default!;
    [Inject] private ILogger<ReportReviewQueue> Log { get; set; } = default!;
    private ReviewStage stage;
    private string search = "";
    private PageResult<ReportRow> result = new([], 0, 1, 20);
    [Inject] private ReviewModeration Moderation { get; set; } = default!;
    private ReviewDecision? selected;
    private bool correcting, publicationPreview;
    private bool loading;
    private string? loadError;
    private int version;

    private static Color ReviewColor(string status) => status.Trim().ToLowerInvariant() switch
    {
        "pendiente de revisión" or "pendiente" or "sin validar" or "necesita corrección" => Color.Warning,
        "validado" or "aprobado" => Color.Success,
        "rechazado" or "no aprobado" => Color.Error,
        _ => Color.Info
    };

    protected override Task LoadAsync() => Refresh(1);

    private Task ChangeTab(int index)
    {
        stage = (ReviewStage)index;
        return Refresh(1);
    }

    private Task ChangeSearch(string value)
    {
        search = value ?? "";
        return Refresh(1);
    }

    private async Task Refresh(int page)
    {
        var request = ++version;
        loading = true;
        result = new([], 0, 1, 20);
        loadError = null;
        try
        {
            var rows = await Reports.GetReviewPageAsync(stage, search, page);
            if (request == version)
                result = rows;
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

    private Task Publish() => RunAsync(async () =>
    {
        await Moderation.PublishAsync(selected!);
        Close();
        await ChangeTab((int)ReviewStage.Published);
    }, "Ficha publicada.");

    private void Close()
    {
        correcting = publicationPreview = false;
        selected = null;
    }
}
