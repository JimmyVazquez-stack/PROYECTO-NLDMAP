using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc;
using NLDMAP.Application.Accounts;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Security;
using NLDMAP.Infrastructure.Identity;

namespace NLDMAP.Server.Security.Authentication;

internal static class AccountsEndpoints
{
    internal static void MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/Account/Public/ChangePassword", ChangePasswordAsync).RequireAuthorization();
        endpoints.MapPost("/Account/Admin/ChangePassword", ChangePasswordAsync).RequireAuthorization(PermissionNames.Access);
        endpoints.MapPost("/Account/Public/Logout", SignOutAsync).RequireAuthorization();
        endpoints.MapPost("/Account/Admin/Logout", SignOutAsync).RequireAuthorization();
        endpoints.MapOwnProfilePhotos();
    }
    private static async Task<IResult> ChangePasswordAsync(
        HttpContext context, [FromForm] string currentPassword, [FromForm] string newPassword,
        [FromForm] string confirmPassword, IAccountLifecycle accounts, IOptions<IdentityOptions> options,
        SignInManager<ApplicationUser> signInManager)
    {
        var citizen = context.Request.Path.StartsWithSegments("/Account/Public");
        var profile = citizen ? "/Account/Profile" : "/Admin/Profile";
        if (newPassword != confirmPassword)
            return Results.LocalRedirect(profile + "?password=mismatch#seguridad");
        if (currentPassword.Length > 1024 || newPassword.Length is < 12 or > 1024)
            return Results.LocalRedirect(profile + "?password=invalid#seguridad");
        try
        {
            var actor = CurrentActor.FromPrincipal(context.User, options.Value);
            await accounts.ChangeOwnPasswordAsync(actor, currentPassword, newPassword);
        }
        catch (AdministrationException)
        {
            return Results.LocalRedirect(profile + "?password=invalid#seguridad");
        }

        await signInManager.SignOutAsync();
        return Results.LocalRedirect("/Account/Login");
    }

    static async Task<IResult> SignOutAsync(
        HttpContext context,
        IAntiforgery antiforgery,
        SignInManager<ApplicationUser> signInManager)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.BadRequest(
                "No se pudo validar la solicitud. Recarga la página e inténtalo nuevamente.");
        }

        await signInManager.SignOutAsync();

        return Results.LocalRedirect("/Account/Login");
    }
}
