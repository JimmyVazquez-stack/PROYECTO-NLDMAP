using Microsoft.AspNetCore.Identity;
using NLDMAP.Server.Api.Mobile;

namespace NLDMAP.Server.Security.Authentication;

internal static class AuthenticationRegistration
{
    internal static void AddNldmapAuthentication(this IServiceCollection services)
    {
        var authentication = services.AddAuthentication(IdentityConstants.ApplicationScheme);
        authentication.AddIdentityCookies();
        authentication.AddBearerToken(MobileAuthController.Scheme, options =>
        {
            options.BearerTokenExpiration = TimeSpan.FromMinutes(15);
            options.RefreshTokenExpiration = TimeSpan.FromDays(7);
        });
        services.ConfigureAccountCookies();
    }
}