using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using NLDMAP.Infrastructure.Identity;

namespace NLDMAP.Server.Security.Authentication;

internal static class AccountsEndpoints
{
    internal static void MapAccountEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/Account/Public/Logout", SignOutAsync).RequireAuthorization();
        endpoints.MapPost("/Account/Admin/Logout", SignOutAsync).RequireAuthorization();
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

        return Results.LocalRedirect(context.Request.Path.StartsWithSegments("/Account/Public")
            ? "/Account/Public/SignIn" : "/Account/Admin/SignIn");
    }
}