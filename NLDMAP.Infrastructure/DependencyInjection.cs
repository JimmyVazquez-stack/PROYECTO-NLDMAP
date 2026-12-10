using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NLDMAP.Infrastructure.Identity;
using NLDMAP.Infrastructure.Persistence;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Accounts;
using NLDMAP.Infrastructure.Administration;
using NLDMAP.Infrastructure.Catalogs;
using NLDMAP.Infrastructure.Reports;
using NLDMAP.Application.Reports;
using NLDMAP.Application.Reports.Contributions;
using NLDMAP.Infrastructure.Reports.Graph;

namespace NLDMAP.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure( this IServiceCollection services, IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection");

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Falta configurar ConnectionString:DefaultConnection");
            }

            services.AddDbContextFactory<ApplicationDbContext>(options => { options.UseNpgsql(connectionString); });
            services.AddIdentityCore<ApplicationUser>(options => { options.User.RequireUniqueEmail = true; options.Password.RequiredLength = 12; })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddSignInManager<ActiveSignInManager>()
                .AddDefaultTokenProviders();
            services.AddScoped<IdentitySeeder>();
            services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));
            services.AddScoped<IAdministrationStore, AdministrationStore>();
            services.AddScoped<IAccountLifecycle, AccountLifecycle>();
            services.AddScoped<ICitizenAccounts, CitizenAccounts>();
            services.AddScoped<IAccountProfileStore, AccountProfileStore>();
            services.AddSingleton<IAccountPhotoEncoder, AccountPhotoEncoder>();
            services.AddScoped<AccountProfileService>();
            services.AddScoped<AccountEmailSender>();
            services.AddMongoCatalogs(configuration);
            services.AddSingleton<IReportStore, MongoReportStore>();
            services.AddSingleton<MongoPublishedReportStore>();
            services.AddScoped<PublishedReportBackfill>();
            services.AddScoped<DemoReportSeeder>();
            services.AddScoped<ReportAccess>();
            services.AddScoped<ReportCatalogs>();
            services.AddScoped<ReportService>();
            services.AddSingleton<ISightingStore, MongoSightingStore>();
            services.AddScoped<SightingService>();
            services.AddSingleton<IReportReviewStore, MongoReportReviewStore>();
            services.AddScoped<ReviewModeration>();
            services.AddReportGraph(configuration);

            return services;
        }
    }
}
