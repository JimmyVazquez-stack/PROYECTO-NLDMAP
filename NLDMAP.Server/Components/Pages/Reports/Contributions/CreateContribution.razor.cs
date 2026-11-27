using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using MongoDB.Driver;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Reports;
using NLDMAP.Domain.Reports;
using NLDMAP.Server.Components.Pages.Reports.Shared;

namespace NLDMAP.Server.Components.Pages.Reports.Contributions;

public partial class CreateContribution : IDisposable
{
    private const long MaxImageBytes = 5 * 1024 * 1024;

    [Inject] private IMongoDatabase Database { get; set; } = default!;
    [Inject] private ICurrentActor CurrentActor { get; set; } = default!;
    [Inject] private ReportService Reports { get; set; } = default!;
    [Inject] private ILogger<CreateContribution> Logger { get; set; } = default!;
    [SupplyParameterFromQuery(Name = "report")] public string? ReportFolio { get; set; }

    private readonly CancellationTokenSource lifetime = new();
    private PublishedSightingStore.PublishedReport? linkedReport;
    private IReadOnlyList<PublishedSightingStore.PublishedReport> publishedReports = [];
    private IReadOnlyList<ReportLocationMap.Pin> pins = [];
    private CoordenadasReporte? point;
    private string? personName;
    private string contributionId = NewFolio();
    private string? receipt;
    private string? error;
    private bool loading;
    private bool busy;
    private bool showMap;
    private DateTime? date;
    private TimeSpan? time;
    private string? place;
    private string? description;
    private string? imageName;
    private PublishedSightingStore.SightingImage? image;
    private int pageVersion;
    private int imageVersion;
    private bool readingImage;

    protected override async Task OnParametersSetAsync()
    {
        var version = ++pageVersion;
        var folio = ReportFolio;
        loading = true;
        linkedReport = null;
        personName = null;
        publishedReports = [];
        receipt = error = null;
        place = description = null;
        date = null;
        time = null;
        busy = false;
        showMap = false;
        contributionId = NewFolio();
        ClearPoint();
        ClearImage();

        try
        {
            var store = new PublishedSightingStore(Database);
            if (folio is null)
            {
                var entries = await store.ListAsync(lifetime.Token);
                if (version == pageVersion)
                    publishedReports = entries;
                return;
            }

            var report = folio.Length is > 0 and <= 100 ? await store.FindAsync(folio, lifetime.Token) : null;
            var ownerCopy = report is null ? null : await Reports.GetAsync(false, report.Folio);
            if (version != pageVersion)
                return;

            linkedReport = report;
            if (report is null)
            {
                error = "El reporte solicitado no está disponible para recibir avistamientos.";
            }
            else if (ownerCopy is not null)
            {
                personName = ReportDetails.Join(" ", ownerCopy.Persona.Nombres, ownerCopy.Persona.PrimerApellido,
                    ownerCopy.Persona.SegundoApellido, ownerCopy.Persona.Apodos);
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception exception) when (exception is MongoException or TimeoutException or AdministrationException)
        {
            Logger.LogWarning(exception, "No se pudieron cargar los reportes publicados.");
            if (version == pageVersion)
                error = "No se pudieron consultar los reportes publicados.";
        }
        finally
        {
            if (version == pageVersion)
                loading = false;
        }
    }

    private void ToggleMap() => showMap = !showMap;

    private void ClearPoint()
    {
        point = null;
        pins = [];
    }

    private void SelectPoint(CoordenadasReporte selected)
    {
        if (busy)
            return;
        point = selected;
        pins = [new(selected.Latitud, selected.Longitud, "Punto del avistamiento")];
    }

    private void ClearImage()
    {
        imageVersion++;
        readingImage = false;
        image = null;
        imageName = null;
    }

    private async Task SelectImageAsync(InputFileChangeEventArgs args)
    {
        ClearImage();
        var version = imageVersion;
        var file = args.File;
        var contentType = file.ContentType;
        error = null;
        if (file.Size is <= 0 or > MaxImageBytes || contentType is not ("image/jpeg" or "image/png"))
        {
            error = "Selecciona una imagen JPG o PNG de hasta 5 MB.";
            return;
        }

        readingImage = true;
        try
        {
            await using var stream = file.OpenReadStream(MaxImageBytes, lifetime.Token);
            using var buffer = new MemoryStream((int)file.Size);
            await stream.CopyToAsync(buffer, lifetime.Token);
            if (version != imageVersion)
                return;

            var bytes = buffer.ToArray();
            if (!IsExpectedImage(bytes, contentType))
            {
                error = "El archivo no corresponde a una imagen JPG o PNG.";
                return;
            }

            imageName = Path.GetFileName(file.Name);
            image = new(imageName, contentType, bytes);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception exception) when (exception is IOException or Microsoft.JSInterop.JSException)
        {
            if (version == imageVersion)
                error = "No se pudo leer la imagen. Vuelve a seleccionarla.";
        }
        finally
        {
            if (version == imageVersion)
                readingImage = false;
        }
    }

    private async Task SubmitAsync()
    {
        if (busy || readingImage || receipt is not null || linkedReport is not { } report)
            return;

        var observedDate = date?.Date;
        var observedPlace = place?.Trim();
        var observedDescription = description?.Trim();
        var coordinates = point;
        var observedTime = time;
        error = observedDate is null || observedDate > DateTime.Today ? "Indica una fecha de observación válida." :
            string.IsNullOrEmpty(observedPlace) || observedPlace.Length > 300 ? "Escribe un lugar de hasta 300 caracteres." :
            string.IsNullOrEmpty(observedDescription) || observedDescription.Length > 4000 ? "Escribe una observación de hasta 4000 caracteres." :
            coordinates is null || !CoordenadasReporte.EsValida(coordinates.Latitud, coordinates.Longitud) ? "Marca un punto en el mapa." :
            observedTime < TimeSpan.Zero || observedTime >= TimeSpan.FromDays(1) ? "Indica una hora aproximada válida." :
            null;

        if (error is not null)
            return;

        var version = pageVersion;
        var folio = contributionId;
        var attachment = image;
        busy = true;
        try
        {
            var actor = await CurrentActor.GetAsync();
            if (version != pageVersion)
                return;
            if (string.IsNullOrWhiteSpace(actor.UserId))
            {
                error = "Inicia sesión para enviar el avistamiento.";
                return;
            }

            var saved = await new PublishedSightingStore(Database).SaveAsync(report.Folio, actor.UserId, folio,
                observedDate!.Value, observedTime, observedPlace!, observedDescription!, coordinates!, attachment, lifetime.Token);
            if (version != pageVersion)
                return;
            if (saved)
            {
                receipt = folio;
                ClearImage();
            }
            else
                error = "El reporte ya no está disponible para recibir avistamientos.";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception exception) when (exception is MongoException or TimeoutException or AdministrationException)
        {
            Logger.LogWarning(exception, "No se pudo guardar el avistamiento.");
            if (version == pageVersion)
                error = "No se pudo registrar el avistamiento. Inténtalo de nuevo.";
        }
        finally
        {
            if (version == pageVersion)
                busy = false;
        }
    }

    private static bool IsExpectedImage(ReadOnlySpan<byte> bytes, string contentType) =>
        contentType == "image/jpeg" ? bytes.StartsWith(new byte[] { 0xff, 0xd8, 0xff }) :
        bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a });

    private static string NewFolio() => $"AV-{Guid.NewGuid():N}".ToUpperInvariant();

    public void Dispose()
    {
        lifetime.Cancel();
        lifetime.Dispose();
    }
}
