using NLDMAP.Application.Administration;
using NLDMAP.Domain.Reports;

namespace NLDMAP.Application.Reports;

public interface IReportStore
{
    Task<IReadOnlyList<AnalysisReport>> GetAnalysisAsync(bool includeLocalExamples);
    Task CreateAsync(Reporte report);
    Task<PageResult<ReportRow>> GetPageAsync(string? authorId, int page, ReviewStage? stage = null, string? search = null);
    Task<IReadOnlyList<ReportMapPoint>> GetMapAsync(bool publicOnly, string? authorId, string? contributorId = null);
    Task<Reporte?> GetAsync(string id, string? authorId);
}
