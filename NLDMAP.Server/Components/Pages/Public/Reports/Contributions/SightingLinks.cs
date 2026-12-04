namespace NLDMAP.Server.Components.Pages.Public.Reports.Contributions;

internal static class SightingLinks
{
    internal static string DetailUrl(string folio) => $"/reports/published?report={Uri.EscapeDataString(folio)}";
    internal static string CaptureUrl(string folio) => $"/reports/sightings/new?report={Uri.EscapeDataString(folio)}";
}
