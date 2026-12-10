namespace NLDMAP.Application.Reports;

public enum ReviewAction { RequestCorrections, Validate, Publish, UpdatePublication }

public sealed record PublicationContent(string Name, string? Description, bool ShowPhotos, bool ShowMapPin);

public sealed record ReviewChange(ReviewAction Action, string ReviewerId, string? Reason = null,
    string[]? ApprovedSections = null, IReadOnlyList<(string Label, string? Value)>? Corrections = null,
    PublicationContent? Publication = null);

public interface IReportReviewStore
{
    Task<ReviewDecision> OpenAsync(string folio);
    Task SaveAsync(ReviewDecision decision, ReviewChange change);
}
