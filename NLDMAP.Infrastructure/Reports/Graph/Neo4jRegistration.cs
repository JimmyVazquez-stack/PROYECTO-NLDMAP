using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Neo4j.Driver;

namespace NLDMAP.Infrastructure.Reports.Graph;

internal static class Neo4jRegistration
{
    internal static void AddReportGraph(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IDriver>(_ =>
        {
            string Required(string name) => !string.IsNullOrWhiteSpace(configuration[$"Neo4j:{name}"])
                ? configuration[$"Neo4j:{name}"]!
                : throw new InvalidOperationException($"Falta configurar Neo4j:{name}.");

            return GraphDatabase.Driver(Required("Uri"), AuthTokens.Basic(Required("Username"), Required("Password")));
        });
        services.AddScoped<ReportGraphSync>();
    }
}
