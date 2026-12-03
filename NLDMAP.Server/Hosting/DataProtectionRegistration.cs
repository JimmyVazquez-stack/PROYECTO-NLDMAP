using Microsoft.AspNetCore.DataProtection;

namespace NLDMAP.Server.Hosting;

internal static class DataProtectionRegistration
{
    internal static IServiceCollection AddNldmapDataProtection(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var keysPath = configuration["DataProtection:KeysPath"];

        if (!string.IsNullOrWhiteSpace(keysPath))
        {
            services.AddDataProtection()
                .SetApplicationName("NLDMAP")
                .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }
        return services;
    }
}