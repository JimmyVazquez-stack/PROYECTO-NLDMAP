using NLDMAP.Application.Administration;
using NLDMAP.Domain.Reports;

namespace NLDMAP.Application.Reports;

public interface IReportStore
{
    Task<IReadOnlyList<AnalysisReport>> GetAnalysisAsync(bool includeLocalExamples);
    Task CreateAsync(Reporte report);
    Task<PageResult<ReportRow>> GetPageAsync(string? authorId, int page, MapReviewStatus? stage = null, string? search = null);
    Task<long> CountPublicReportsAsync();
    Task<IReadOnlyList<ReportMapPoint>> GetMapAsync(bool publicOnly, string? authorId, string? contributorId = null, bool includePerson = true);
    Task<byte[]?> GetPublicPhotoAsync(string id, int index, CancellationToken cancellation);
    Task<OwnReportStatus?> GetOwnStatusAsync(string id, string authorId);
    Task<Reporte?> GetAsync(string id, string? authorId);
}
