namespace NLDMAP.Application.Security;

public static class RoleNames
{
    public const string Administrator = "Administrador del sistema";
    public const string Analyst = "Analista";
    public const string ReportManager = "Gestor de reportes";
    public const string Guest = "Invitado";
    public const string Reporter = "Reportante";

    public static bool IsCitizenRole(string? name) =>
        string.Equals(name, Guest, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, Reporter, StringComparison.OrdinalIgnoreCase);

    public static bool HasCitizenProfile(ICollection<string> roles) =>
        roles.Count == 0 || roles.Any(IsCitizenRole);

    public static readonly string[] SystemRoles =
        [Guest, Reporter, Administrator, Analyst, ReportManager];

    public static IReadOnlyList<string> EssentialStaffPermissions(string? role) =>
        role?.ToUpperInvariant() switch
        {
            "ANALISTA" => [PermissionNames.ReportsAnalyze, PermissionNames.ReportsMap],
            "GESTOR DE REPORTES" => [PermissionNames.ReportsRead, PermissionNames.ReportsReview, PermissionNames.ReportsMap],
            _ => []
        };

}