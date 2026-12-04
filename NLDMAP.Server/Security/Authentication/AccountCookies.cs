using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Identity;
using NLDMAP.Infrastructure.Identity;
using NLDMAP.Application.Security;

namespace NLDMAP.Server.Security.Authentication;

internal static class AccountCookies
{
    internal static void ConfigureAccountCookies(this IServiceCollection services)
    {
        services.ConfigureApplicationCookie(options =>
        {
            options.LoginPath = "/Account/Admin/SignIn";
            options.AccessDeniedPath = "/Account/AccessDenied";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Events.OnRedirectToLogin = context =>
            {
                var citizenPage = IsPublicPage(context.HttpContext);
                context.Response.Redirect(citizenPage ? "/Account/Public/SignIn" : context.RedirectUri);
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = async context =>
            {
                if (IsPublicPage(context.HttpContext))
                {
                    var authorization = context.HttpContext.RequestServices.GetRequiredService<IAuthorizationService>();
                    var staff = await authorization.AuthorizeAsync(context.HttpContext.User, PermissionNames.Access);
                    context.Response.Redirect(staff.Succeeded ? context.RedirectUri : "/Account/Profile");
                    return;
                }
                context.Response.Redirect(context.RedirectUri);
            };
            options.Events.OnValidatePrincipal = async context =>
            {
                await SecurityStampValidator.ValidatePrincipalAsync(context);
                if (context.Principal?.Identity?.IsAuthenticated != true) return;
                var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await users.GetUserAsync(context.Principal);
                if (user == null || !user.IsActive) context.RejectPrincipal();
            };
        });
    }

    private static bool IsPublicPage(HttpContext context)
    {
        var page = context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>()?.Type;
        return context.Request.Path.StartsWithSegments("/Account/Public") ||
            page?.Namespace?.StartsWith("NLDMAP.Server.Components.Pages.Public.", StringComparison.Ordinal) == true;
    }
}
