using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using MudBlazor.Services;
using NLDMAP.Application.Administration;
using NLDMAP.Infrastructure;
using NLDMAP.Server.Components;
using NLDMAP.Server.Hosting;
using NLDMAP.Server.Security.Authentication;
using NLDMAP.Server.Security.Authorization;
using NLDMAP.Server.Startup;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
var configuration = builder.Configuration;

// Alojamiento y persistencia
services.AddNldmapForwardHeaders(configuration);
services.AddNldmapDataProtection(configuration);
services.AddInfrastructure(configuration);

// Seguridad de las cuentas
services.AddNldmapAuthentication();
services.AddNldmapAuthorization();
services.AddNldmapRateLimiting();

services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(30);
});

// Blazor y controladores HTTP
services.AddRazorComponents()
    .AddInteractiveServerComponents();

services.AddCascadingAuthenticationState();
services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();
services.AddMudServices();
services.AddControllers();

// Servicios de administración
services.AddScoped<ICurrentActor, CurrentActor>();
services.AddScoped<AdministrationService>();
services.AddMemoryCache();
services.AddScoped<AdministrationAccessCache>();

var app = builder.Build();

// Los comandos de inicialización terminan antes de levantar el servidor.
if (await app.RunStartupTaskAsync())
{
    return;
}

// Pipeline HTTP
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api/mobile"),
    web => web.UseStatusCodePagesWithReExecute(
        "/not-found", // Mantener la ruta base para el 404 público
        createScopeForStatusCodePages: true));

// NOTA: La diferenciación entre 404 Admin y Público debe gestionarse en el circuito interactivo
// o mediante un middleware más granular si se requiere diferente contenido, pero la ruta base se mantiene.


app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseAntiforgery();

// Endpoints
app.MapStaticAssets().ShortCircuit();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Configuración de 404: Se manejará a nivel de middleware/UseWhen para diferenciar áreas.
// Los componentes individuales (como NotFound.razor) manejarán su propio layout/ruta si es específico.

app.MapControllers();
app.MapAccountEndpoints();

app.MapGet("/health/live", () => Results.Ok(new { status = "ok" }))
    .AllowAnonymous();

app.Run();