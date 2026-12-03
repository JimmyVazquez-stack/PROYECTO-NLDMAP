using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace NLDMAP.Server.Hosting;

internal static class ReverseProxyRegistration
{
    internal static IServiceCollection AddNldmapForwardHeaders(this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            var knowProxy = configuration["ReverseProxy:KnowProxy"];

            if (!string.IsNullOrEmpty(knowProxy))
            {
                options.KnownProxies.Add(IPAddress.Parse(knowProxy));
            }
        });
        return services;
    }
}