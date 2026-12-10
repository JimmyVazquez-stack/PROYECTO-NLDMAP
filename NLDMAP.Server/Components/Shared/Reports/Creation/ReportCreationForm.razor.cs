using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Reports;
using NLDMAP.Application.Reports.Contributions;
using NLDMAP.Domain.Catalogs;
using NLDMAP.Domain.Reports;

namespace NLDMAP.Server.Components.Shared.Reports.Creation;

public partial class ReportCreationForm
{
    [Parameter] public RenderFragment<string>? SuccessActions { get; set; }

    private const int ReviewStep = 4;
    private static readonly string[] StepLabels = ["Persona", "Hechos", "Ubicación", "Datos adicionales", "Revisión"];
    private static readonly string[] StepHeadings =
        ["Identificación de la persona", "Hechos", "Ubicación", "Datos adicionales", "Resumen del reporte"];
    [Inject] private ReportService Reports { get; set; } = default!;
    [Inject] private ILogger<ReportCreationForm> Logger { get; set; } = default!;

    private readonly ReportInput input = new();
    private ReportCatalogOptions? options;
    private Reportante? reporter;
    private IReadOnlyList<AsentamientoPostal> postalMatches = [];
    private IReadOnlyList<ReportLocationMap.Pin> locationPins = [];
    private string? postalNotice;
    private string? folio;
    private string? reviewPhysicalTraits;
    private string? reviewVehicle;
    private ReportCatalogOption? vehicleColor;
    private string? error;
    private int activeStep;
    private ElementReference stepHeading;
    private bool focusStep;
    private bool loading;
    private bool saving;
    private bool searchingPostal;
    private bool hasAliases;
    private bool hasPersonalDetails;
    private bool hasDisabilities;
    private bool hasCircumstance;
    private bool hasIncidentDates;
    private bool hasAddress;
    private bool hasMapPoint;
    private bool hasReporterRelationship;
    private bool hasVehicle;
    private bool hasInvolvedPerson;

    private const int MaxUploadBytes = 10 * 1024 * 1024;
    private readonly List<string> photoPreviews = [];
    private bool readingPhotos;
    private string? photoError;
    private int photoSelection;
    private bool NavigationBlocked => loading || saving || readingPhotos || searchingPostal;

    private async Task AddPhotosAsync(InputFileChangeEventArgs selection)
    {
        if (readingPhotos || saving)
            return;

        photoError = null;
        var remaining = ReportInput.MaxPhotos - input.Photos.Count;
        if (selection.FileCount > remaining)
        {
            photoError = $"Puedes adjuntar hasta {ReportInput.MaxPhotos} fotos en total.";
            photoSelection++;
            return;
        }

        readingPhotos = true;
        try
        {
            var photos = new List<byte[]>();
            foreach (var file in selection.GetMultipleFiles(remaining))
            {
                if (file.Size is <= 0 or > MaxUploadBytes || file.ContentType is not ("image/jpeg" or "image/png"))
                    throw new AdministrationException("Selecciona fotos JPG o PNG de hasta 10 MB cada una.");

                // Resize and re-encode in the browser before transferring the image.
                var image = await file.RequestImageFileAsync("image/jpeg", 1600, 1600);
                await using var stream = image.OpenReadStream(ReportInput.MaxPhotoBytes);
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer);
                var bytes = buffer.ToArray();
                if (!SightingService.IsExpectedImage(bytes, "image/jpeg"))
                    throw new AdministrationException("Una de las fotos no se pudo convertir. Revisa que se abra como imagen.");

                photos.Add(bytes);
            }

            foreach (var photo in photos)
            {
                input.Photos.Add(photo);
                photoPreviews.Add("data:image/jpeg;base64," + Convert.ToBase64String(photo));
            }
        }
        catch (AdministrationException exception)
        {
            photoError = exception.Message;
        }
        catch (Exception exception) when (exception is IOException or JSException or InvalidOperationException)
        {
            photoError = "No se pudieron preparar las fotos. Selecciona imágenes más pequeñas o vuelve a intentarlo.";
        }
        finally
        {
            readingPhotos = false;
            photoSelection++;
        }
    }

    private void RemovePhoto(int index)
    {
        input.Photos.RemoveAt(index);
        photoPreviews.RemoveAt(index);
        photoError = null;
    }

    private string ReviewName => JoinKnown(" ", input.Nombres, input.PrimerApellido, input.SegundoApellido, input.Apodos);
    private string ReviewLocation => JoinKnown(", ", input.Asentamiento, input.Municipio, input.Estado, input.CodigoPostal);

    protected override Task OnInitializedAsync() => LoadCatalogsAsync();

    private async Task LoadCatalogsAsync()
    {
        loading = true;
        error = null;
        try
        {
            (options, reporter) = await Reports.GetCreationFormAsync();
        }
        catch (AdministrationException exception)
        {
            error = exception.Message;
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "No se pudieron cargar los datos del formulario de reporte");
            error = "No se pudieron cargar los datos del formulario. Inténtalo nuevamente.";
        }
        finally
        {
            loading = false;
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!focusStep)
            return;

        focusStep = false;
        try { await stepHeading.FocusAsync(preventScroll: true); }
        catch (JSDisconnectedException) { }
    }

    private void GoToStep(int step)
    {
        if (NavigationBlocked || step < 0 || step > ReviewStep || step == activeStep)
            return;

        activeStep = step;
        error = null;
        focusStep = true;
    }

    private async Task AdvanceAsync()
    {
        if (NavigationBlocked || options is not { } catalog || folio is not null)
            return;

        error = null;
        try
        {
            switch (activeStep)
            {
                case 0:
                    ReportService.ValidatePerson(input);
                    reviewPhysicalTraits = ReportService.DescribePhysicalTraits(input, catalog);
                    break;
                case 1: ReportService.ValidateFacts(input); break;
                case 2: ReportService.ValidateLocation(input); break;
                case 3:
                    ReportService.ValidateVehicle(input);
                    reviewVehicle = JoinKnown(" · ", input.MarcaVehiculo, input.ModeloVehiculo,
                        input.AnoVehiculo?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        vehicleColor?.Nombre, input.PlacaVehiculo);
                    if (reviewVehicle == "Sin datos")
                        reviewVehicle = null;
                    break;
                case ReviewStep:
                    saving = true;
                    folio = await Reports.CreateAsync(input);
                    return;
            }
            GoToStep(activeStep + 1);
        }
        catch (AdministrationException exception)
        {
            error = exception.Message;
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "No se pudo guardar el reporte");
            error = "No se pudo guardar el reporte. Puedes intentarlo nuevamente.";
        }
        finally
        {
            saving = false;
        }
    }

    private Task<IEnumerable<ReportCatalogOption>> SearchVehicleColors(string? search, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var colors = options?.Colores ?? [];
        var term = search?.Trim();
        return Task.FromResult<IEnumerable<ReportCatalogOption>>(string.IsNullOrEmpty(term) ? colors :
            colors.Where(color => System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(
                color.Nombre, term, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0));
    }

    private void SelectVehicleColor(ReportCatalogOption? color)
    {
        vehicleColor = color;
        input.ColorVehiculoId = color?.Id;
    }

    private string? DisabilityName(Guid id) =>
        options?.Discapacidades.FirstOrDefault(disability => disability.Id == id)?.Nombre;

    private void ClearPersonalDetails()
    {
        input.SexoId = null;
        input.OrientacionSexualId = null;
        input.NacionalidadId = null;
        input.OcupacionId = null;
    }

    private void ClearIncidentDates()
    {
        input.FechaHechos = null;
        input.HoraHechos = null;
        input.FechaDeteccion = null;
    }

    private void ClearAddress()
    {
        PostalCodeChanged(null);
        input.Estado = null;
        input.Municipio = null;
        input.Asentamiento = null;
        input.Calle = null;
        input.Referencias = null;
    }

    private void ClearVehicle()
    {
        input.MarcaVehiculo = null;
        input.ModeloVehiculo = null;
        input.AnoVehiculo = null;
        input.PlacaVehiculo = null;
        SelectVehicleColor(null);
    }

    private void ClearInvolvedPerson()
    {
        input.NombrePersonaRelacionada = null;
        input.ParentescoPersonaRelacionadaId = null;
        input.DescripcionPersonaRelacionada = null;
    }

    private void PostalCodeChanged(string? value)
    {
        input.CodigoPostal = value;
        postalMatches = [];
        postalNotice = null;
    }

    private async Task FindPostalAsync()
    {
        var code = input.CodigoPostal?.Trim();
        if (code is null || code.Length != 5 || !code.All(char.IsAsciiDigit))
        {
            postalNotice = "Escribe un código postal de cinco dígitos.";
            return;
        }

        searchingPostal = true;
        postalNotice = null;
        try
        {
            var matches = await Reports.FindPostalAsync(code);
            if (code != input.CodigoPostal?.Trim())
                return;

            postalMatches = matches;
            if (matches.Count == 0)
                postalNotice = "No hay resultados en SEPOMEX. Puedes escribir la ubicación manualmente.";
        }
        catch (Exception exception)
        {
            Logger.LogWarning(exception, "No se pudo consultar SEPOMEX para el reporte");
            postalNotice = "No se pudo consultar SEPOMEX. Puedes escribir la ubicación manualmente.";
        }
        finally
        {
            searchingPostal = false;
        }
    }

    private void SelectPostal(string? key)
    {
        if (postalMatches.FirstOrDefault(item => item.Clave == key) is not { } match)
            return;

        input.Estado = match.Estado;
        input.Municipio = match.Municipio;
        input.Asentamiento = match.Asentamiento;
    }

    private void SelectCoordinates(CoordenadasReporte point) => SetCoordinates(point.Latitud, point.Longitud);
    private void SetLatitude(double? value) => SetCoordinates(value, input.Longitud);
    private void SetLongitude(double? value) => SetCoordinates(input.Latitud, value);
    private void ClearCoordinates() => SetCoordinates(null, null);

    private void SetCoordinates(double? latitude, double? longitude)
    {
        input.Latitud = latitude;
        input.Longitud = longitude;
        locationPins = latitude is { } lat && longitude is { } lng && CoordenadasReporte.EsValida(lat, lng)
            ? [new ReportLocationMap.Pin(lat, lng)]
            : [];
    }

    private static string JoinKnown(string separator, params string?[] parts)
    {
        var text = string.Join(separator, parts.Where(part => !string.IsNullOrWhiteSpace(part)));
        return text.Length == 0 ? "Sin datos" : text;
    }
}
