using NLDMAP.Application.Administration;
using NLDMAP.Domain.Reports;

namespace NLDMAP.Application.Reports.Contributions;

public sealed record PublishedReport(string Folio, string? Municipality, string? State)
{
    public string Location => string.Join(", ", new[] { Municipality, State }.Where(value => !string.IsNullOrWhiteSpace(value)));
}

public sealed record SearchSheet(PublishedReport Report, string Name, string? Description, string? Date, int PhotoCount = 0, bool IsDemo = false);
public sealed record SightingImage(string Name, string ContentType, byte[] Bytes);
public sealed record SightingSubmission(string Folio, string ReportFolio, DateTime SubmittedUtc, string Status);
public sealed record SightingInput(string Id, string ReportFolio, DateTime Date, TimeSpan? Time, string Place,
    string Description, CoordenadasReporte Coordinates, SightingImage? Image);

public interface ISightingStore
{
    Task<IReadOnlyList<PublishedReport>> ListAsync(CancellationToken cancellation);
    Task<SearchSheet?> GetSheetAsync(string folio, CancellationToken cancellation);
    Task<bool> SaveAsync(string actorId, SightingInput input, CancellationToken cancellation);
    Task<PageResult<SightingSubmission>> GetMineAsync(string actorId, int page);
}
