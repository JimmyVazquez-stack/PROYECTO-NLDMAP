using NLDMAP.Application.Administration;
using NLDMAP.Domain.Reports;

namespace NLDMAP.Application.Reports.Contributions;

public sealed class SightingService(ICurrentActor current, ReportAccess access, ISightingStore store)
{
    public const int MaxImageBytes = 5 * 1024 * 1024;

    private async Task<ActorSession> RequireContributorAsync()
    {
        var actor = await current.GetAsync();
        if (!await access.CanCreateAsync(actor))
            throw new AdministrationException("Tu cuenta no tiene permiso para registrar avistamientos.");
        return actor;
    }

    public async Task<IReadOnlyList<PublishedReport>> ListAsync(CancellationToken cancellation)
    {
        await RequireContributorAsync();
        return await store.ListAsync(cancellation);
    }

    public async Task<SearchSheet?> GetSheetAsync(string folio, CancellationToken cancellation = default)
    {
        await RequireContributorAsync();
        var sheet = await GetPublishedSheetAsync(folio, cancellation);
        return sheet is { IsDemo: false } ? sheet : null;
    }

    public Task<SearchSheet?> GetPublishedSheetAsync(string folio, CancellationToken cancellation = default) =>
        folio.Length is > 0 and <= 100 ? store.GetSheetAsync(folio, cancellation) : Task.FromResult<SearchSheet?>(null);

    public async Task<PageResult<SightingSubmission>> GetMineAsync(int page)
    {
        var actor = await current.GetAsync();
        await access.RequireReadAsync(actor, all: false);
        return await store.GetMineAsync(actor.UserId, page);
    }

    public static bool IsExpectedImage(ReadOnlySpan<byte> bytes, string contentType) => contentType switch
    {
        "image/jpeg" => bytes.StartsWith(new byte[] { 0xff, 0xd8, 0xff }),
        "image/png" => bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }),
        _ => false
    };

    public async Task<bool> SubmitAsync(SightingInput input, CancellationToken cancellation)
    {
        var actor = await RequireContributorAsync();
        if (!input.Id.StartsWith("AV-", StringComparison.Ordinal) || !Guid.TryParseExact(input.Id[3..], "N", out _))
            throw new AdministrationException("El folio del avistamiento no es válido.");
        if (input.Date.Date > DateTime.Today || input.Time < TimeSpan.Zero || input.Time >= TimeSpan.FromDays(1))
            throw new AdministrationException("Indica una fecha y hora de observación válidas.");
        if (input.Place.Trim().Length is 0 or > 300 || input.Description.Trim().Length is 0 or > 4000 ||
            !CoordenadasReporte.EsValida(input.Coordinates.Latitud, input.Coordinates.Longitud))
            throw new AdministrationException("Revisa el lugar, la descripción y el punto del avistamiento.");
        if (input.Image is { } image && (image.Bytes.Length > MaxImageBytes || !IsExpectedImage(image.Bytes, image.ContentType)))
            throw new AdministrationException("Selecciona una imagen JPG o PNG de hasta 5 MB.");

        return await store.SaveAsync(actor.UserId, input with
        {
            Place = input.Place.Trim(), Description = input.Description.Trim()
        }, cancellation);
    }
}
