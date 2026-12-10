namespace NLDMAP.Server.Components.Pages.Public.Reports.Contributions;

internal static class SightingLinks
{
    internal static string DetailUrl(string folio) => $"/Reports/Published?report={Uri.EscapeDataString(folio)}";
    internal static string CaptureUrl(string folio) => $"/Reports/Sightings/New?report={Uri.EscapeDataString(folio)}";
}
