using NLDMAP.Server.Hosting;

namespace NLDMAP.Server.Security.Authentication;

internal static class AccountSignInReturn
{
    private static readonly HashSet<string> AllowedPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/", "/Account/Profile", "/Map", "/Reports/Create", "/Reports/Sightings/New", "/Reports/MyReports"
    };

    public static string? Allowed(string? destination)
    {
        if (string.IsNullOrWhiteSpace(destination) || destination.Length > 1024 || destination.Any(char.IsControl) || destination.Contains('\\'))
            return null;

        var queryStart = destination.IndexOf('?');
        var path = PageUrls.NormalizeAlias(queryStart < 0 ? destination : destination[..queryStart]);
        var query = queryStart < 0 ? "" : destination[queryStart..];
        if (AllowedPaths.TryGetValue(path, out var canonical))
            return canonical + query;
        return path.Equals("/Admin", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/Admin/", StringComparison.OrdinalIgnoreCase)
            ? "/Admin" + path["/Admin".Length..] + query : null;
    }

    public static string LoginUrl(string? destination)
    {
        var allowed = Allowed(destination);
        return allowed is null ? "/Account/Login"
            : $"/Account/Login?ReturnUrl={Uri.EscapeDataString(allowed)}";
    }
}
