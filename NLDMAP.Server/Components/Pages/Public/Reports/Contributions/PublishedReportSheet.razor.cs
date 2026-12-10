using Microsoft.AspNetCore.Components;
using NLDMAP.Application.Reports.Contributions;

namespace NLDMAP.Server.Components.Pages.Public.Reports.Contributions;

public partial class PublishedReportSheet
{
    [Inject] private SightingService Sightings { get; set; } = default!;
    [Inject] private ILogger<PublishedReportSheet> Logger { get; set; } = default!;
    [SupplyParameterFromQuery(Name = "report")] public string? Folio { get; set; }
    private SearchSheet? sheet;
    private bool loading;
    private string message = "";
    private int version;
    private string? loadedFolio;
    private bool started;

    protected override async Task OnParametersSetAsync()
    {
        if (started && string.Equals(loadedFolio, Folio, StringComparison.Ordinal))
            return;

        started = true;
        loadedFolio = Folio;
        var request = ++version;
        sheet = null;
        loading = true;
        message = "Este reporte no está disponible para consulta.";
        try
        {
            var result = Folio is { Length: > 0 and <= 100 } folio
                ? await Sightings.GetPublishedSheetAsync(folio) : null;
            if (request == version)
                sheet = result;
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "No se pudo cargar la ficha publicada");
            if (request == version)
                message = "No se pudo cargar la ficha. Intenta nuevamente.";
        }
        finally
        {
            if (request == version)
                loading = false;
        }
    }
}
