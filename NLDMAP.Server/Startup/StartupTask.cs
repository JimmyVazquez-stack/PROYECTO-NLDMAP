using Microsoft.EntityFrameworkCore;
using NLDMAP.Infrastructure.Catalogs;
using NLDMAP.Infrastructure.Identity;
using NLDMAP.Infrastructure.Persistence;
using NLDMAP.Infrastructure.Reports;
using NLDMAP.Infrastructure.Reports.Graph;

namespace NLDMAP.Server.Startup;

internal static class StartupTask
{
    internal static async Task<bool> RunStartupTaskAsync(this WebApplication app)
    {
        var configuration = app.Configuration;

        if (Environment.GetCommandLineArgs().Contains("--sync-fichas-publicadas", StringComparer.Ordinal))
        {
            await using var scope = app.Services.CreateAsyncScope();
            var backfill = scope.ServiceProvider.GetRequiredService<PublishedReportBackfill>();
            var count = await backfill.RunAsync(app.Lifetime.ApplicationStopping);
            app.Logger.LogInformation("Fichas publicadas reconciliadas: {Count}", count);
            return true;
        }

        if (configuration.GetValue<bool>("SeedDemoReports"))
        {
            if (!app.Environment.IsDevelopment())
                throw new InvalidOperationException("Los reportes de demostración se cargan en Development.");

            await using var scope = app.Services.CreateAsyncScope();
            var seeder = scope.ServiceProvider.GetRequiredService<DemoReportSeeder>();
            var inserted = await seeder.SeedAsync(app.Lifetime.ApplicationStopping);
            app.Logger.LogInformation("Reportes de demostración publicados agregados: {Count}", inserted);
            return true;
        }

        if (configuration.GetValue<bool>("SyncReportsNeo4j") ||
            Environment.GetCommandLineArgs().Contains("--sync-reportes-neo4j", StringComparer.Ordinal))
        {
            await using var scope = app.Services.CreateAsyncScope();
            var sync = scope.ServiceProvider.GetRequiredService<ReportGraphSync>();
            var count = await sync.RunAsync(app.Lifetime.ApplicationStopping);
            app.Logger.LogInformation("Reportes sincronizados con Neo4j: {Count}", count);
            return true;
        }

        if (configuration.GetValue<bool>("SeedCatalogs"))
        {
            await using var scope = app.Services.CreateAsyncScope();
            var seeder = scope.ServiceProvider.GetRequiredService<MongoCatalogSeeder>();
            var inserted = await seeder.SeedAsync();

            app.Logger.LogInformation("Catalogos Inicializados. Opciones nuevas: {Inserted} ", inserted);

            return true;

        }

        var migrateDatabase = configuration.GetValue<bool>("MigrateDatabase");
        var seedRoles = configuration.GetValue<bool>("SeedRoles");
        var seedIdentity = configuration.GetValue<bool>("SeedIdentity");

        if (migrateDatabase)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            
            await db.Database.MigrateAsync();
            app.Logger.LogInformation("Migraciones Aplicadas");
        }

        if (seedRoles)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();

            await seeder.SeedSystemRolesAsync();
            app.Logger.LogInformation("Roles del sistema incializadas");
        }

        if (seedIdentity)
        {
            if (!app.Environment.IsDevelopment() &&
                !configuration.GetValue<bool>("BootstrapAdmin:Enabled"))
            {
                throw new InvalidOperationException("Para inicializar Identity en producción habilita BootstrapAdmin:Enabled " +
                "únicamente en el comando de inicialización.");
            }

            var email = configuration["BootstrapAdmin:Email"];
            var password = configuration["BootstrapAdmin:Password"];

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException("Falta configurar los valores de BootstrapAdmin:Email");
            }

            await using var scope = app.Services.CreateAsyncScope();
            var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();
            
            await seeder.SeedAdministratorAsync(email, password);
            
            app.Logger.LogInformation("Usuario administrador inicializado correctamente con el correo {Email}.", email);
        }
        return migrateDatabase || seedIdentity || seedRoles;
    }
}
