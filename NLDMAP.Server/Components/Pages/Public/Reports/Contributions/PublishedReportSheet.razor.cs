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

    protected override async Task OnParametersSetAsync()
    {
        var request = ++version;
        sheet = null;
        loading = true;
        message = "Este reporte no está disponible para consulta.";
        try
        {
            var result = Folio is { Length: > 0 and <= 100 } folio
                ? await Sightings.GetSheetAsync(folio) : null;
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
