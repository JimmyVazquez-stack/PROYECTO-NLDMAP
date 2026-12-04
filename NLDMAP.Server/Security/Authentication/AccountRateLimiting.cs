using System.Threading.RateLimiting;

namespace NLDMAP.Server.Security.Authentication;

internal static class AccountRateLimiting
{
    internal static IServiceCollection AddNldmapRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                HttpMethods.IsPost(context.Request.Method) &&
                (context.Request.Path.StartsWithSegments("/Account") ||
                 context.Request.Path.StartsWithSegments("/api/mobile/auth"))
                    ? RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "local", _ =>
                        new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })
                    : RateLimitPartition.GetNoLimiter("other"));
        });
        
        return services;
    }
}