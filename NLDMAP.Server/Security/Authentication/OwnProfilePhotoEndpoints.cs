using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NLDMAP.Application.Accounts;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Security;

namespace NLDMAP.Server.Security.Authentication;

internal static class OwnProfilePhotoEndpoints
{
    private const int MaxRequestBytes = AccountProfileService.MaxPhotoBytes + 64 * 1024;

    internal static void MapOwnProfilePhotos(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/Account/Profile/Photo", ReadAsync).RequireAuthorization();
        endpoints.MapPost("/Account/Profile/Photo", SaveAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes),
                new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaxRequestBytes })
            .RequireAuthorization();
        endpoints.MapPost("/Admin/Profile/Photo", SaveAsync)
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes),
                new RequestFormLimitsAttribute { MultipartBodyLengthLimit = MaxRequestBytes })
            .RequireAuthorization(PermissionNames.Access);
    }

    private static async Task<IResult> ReadAsync(HttpContext context, AccountProfileService profiles,
        IOptions<IdentityOptions> options, CancellationToken cancellation)
    {
        context.Response.Headers.CacheControl = "private, no-store";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        try
        {
            var actor = CurrentActor.FromPrincipal(context.User, options.Value);
            return await profiles.GetPhotoAsync(actor, cancellation) is { } jpeg
                ? Results.File(jpeg, "image/jpeg") : Results.NotFound();
        }
        catch (AdministrationException)
        {
            return Results.Unauthorized();
        }
    }

    private static async Task<IResult> SaveAsync(HttpContext context, [FromForm] string action, IFormFile? photo,
        AccountProfileService profiles, IOptions<IdentityOptions> options, CancellationToken cancellation)
    {
        var page = context.Request.Path.StartsWithSegments("/Admin") ? "/Admin/Profile" : "/Account/Profile";
        try
        {
            var actor = CurrentActor.FromPrincipal(context.User, options.Value);
            if (action == "remove")
            {
                await profiles.RemovePhotoAsync(actor, cancellation);
                return Results.LocalRedirect(page + "?profilePhoto=removed#profile-photo");
            }
            if (action != "upload" || photo is null)
                return Results.LocalRedirect(page + "?profilePhoto=invalid#profile-photo");

            await using var source = photo.OpenReadStream();
            await profiles.SavePhotoAsync(actor, source, photo.Length, cancellation);
            return Results.LocalRedirect(page + "?profilePhoto=saved#profile-photo");
        }
        catch (AdministrationException)
        {
            return Results.LocalRedirect(page + "?profilePhoto=invalid#profile-photo");
        }
    }
}
