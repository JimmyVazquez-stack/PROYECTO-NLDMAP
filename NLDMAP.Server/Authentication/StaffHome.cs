using System.Security.Claims;
using NLDMAP.Application.Security;

namespace NLDMAP.Server.Authentication;

internal static class StaffHome
{
    internal static string For(ClaimsPrincipal user) =>
        user.IsInRole("Gestor de reportes") && !user.IsInRole(RoleNames.Administrator)
            ? "/report-manager/reports/review"
            : "/admin";
}
