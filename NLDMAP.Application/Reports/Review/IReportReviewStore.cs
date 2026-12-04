namespace NLDMAP.Application.Reports;

public enum ReviewAction { RequestCorrections, Validate, Publish }

public sealed record ReviewChange(ReviewAction Action, string ReviewerId, string? Reason = null,
    string[]? ApprovedSections = null, IReadOnlyList<(string Label, string? Value)>? Corrections = null);

public interface IReportReviewStore
{
    Task<ReviewDecision> OpenAsync(string folio);
    Task SaveAsync(ReviewDecision decision, ReviewChange change);
}
