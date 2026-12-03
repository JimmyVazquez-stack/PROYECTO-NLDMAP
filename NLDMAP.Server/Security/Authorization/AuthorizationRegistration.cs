using Microsoft.AspNetCore.Authorization;
using NLDMAP.Application.Security; 

namespace NLDMAP.Server.Security.Authorization;

internal static class AuthorizationRegistration
{
    internal static IServiceCollection AddNldmapAuthorization(
        this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy(ReportCreationRequirement.Policy, policy =>
                policy.RequireAuthenticatedUser()
                    .AddRequirements(new ReportCreationRequirement()));

            foreach (var permission in PermissionNames.Catalog.Keys.Append(PermissionNames.Access))
            {
                options.AddPolicy(permission, policy =>
                    policy.RequireAuthenticatedUser()
                        .AddRequirements(new PermissionRequirement(permission)));
            }
        });
        
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, ReportCreationAuthorizationHandler>();
        
        return services;
    }
}