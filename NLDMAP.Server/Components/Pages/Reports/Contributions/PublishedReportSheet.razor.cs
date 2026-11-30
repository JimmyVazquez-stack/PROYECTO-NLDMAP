using Microsoft.AspNetCore.Components;
using MongoDB.Driver;
using MudBlazor;
using NLDMAP.Server.Theming;

namespace NLDMAP.Server.Components.Pages.Reports.Contributions;

public partial class PublishedReportSheet
{
    [Inject] private IMongoDatabase Database { get; set; } = default!;
    [SupplyParameterFromQuery(Name = "report")] public string? Folio { get; set; }
    private readonly MudTheme theme = NldmapTheme.CreatePublic();
    private PublishedSightingStore.SearchSheet? sheet;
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
                ? await new PublishedSightingStore(Database).GetSheetAsync(folio) : null;
            if (request == version)
                sheet = result;
        }
        catch (Exception ex) when (ex is MongoException or TimeoutException)
        {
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
