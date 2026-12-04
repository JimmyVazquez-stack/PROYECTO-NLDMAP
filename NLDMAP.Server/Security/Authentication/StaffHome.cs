using System.Security.Claims;
using NLDMAP.Application.Security;

namespace NLDMAP.Server.Security.Authentication;

internal static class StaffHome
{
    internal static string For(ClaimsPrincipal user) =>
        user.IsInRole(RoleNames.ReportManager) && !user.IsInRole(RoleNames.Administrator)
            ? "/Admin/Reports/Review"
            : "/admin";
}
