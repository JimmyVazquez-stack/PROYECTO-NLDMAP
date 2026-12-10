using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Authorization;
using NLDMAP.Application.Security;
using Microsoft.JSInterop;
using System.Security.Claims;

namespace NLDMAP.Server.Components.Pages.Admin.Layouts;

public partial class AdministrationLayout
{
    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    [CascadingParameter]
    private Task<Microsoft.AspNetCore.Components.Authorization.AuthenticationState> Session { get; set; } = default!;

    private const string homeUrl = "/Admin";

    [Inject] private IAuthorizationService Authorization { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    private bool canCreateReports, canReadReports, canAnalyzeReports, canViewReportsMap;
    private bool reportsExpanded, analysisExpanded;
    private string? previousPath;
    private string? sessionName;
    private string ProfileLabel => string.IsNullOrWhiteSpace(sessionName)
        ? "Mi perfil administrativo"
        : $"Mi perfil administrativo · {sessionName}";

    protected override async Task OnParametersSetAsync()
    {
        var user = (await Session).User;
        sessionName = user.FindFirst(ClaimTypes.Email)?.Value ?? user.Identity?.Name;
        canCreateReports = (await Authorization.AuthorizeAsync(user, PermissionNames.ReportsCreate)).Succeeded;
        canReadReports = (await Authorization.AuthorizeAsync(user, PermissionNames.ReportsRead)).Succeeded;
        canAnalyzeReports = (await Authorization.AuthorizeAsync(user, PermissionNames.ReportsAnalyze)).Succeeded;
        canViewReportsMap = (await Authorization.AuthorizeAsync(user, PermissionNames.ReportsMap)).Succeeded;

        var path = Navigation.ToAbsoluteUri(Navigation.Uri).AbsolutePath.TrimEnd('/').ToLowerInvariant();
        if (path != previousPath)
        {
            if (path == "/admin/reports" || path.StartsWith("/admin/reports/", StringComparison.Ordinal))
                reportsExpanded = true;
            if (path.StartsWith("/admin/analysis/", StringComparison.Ordinal))
                analysisExpanded = true;
            previousPath = path;
        }
    }

    private bool _drawerOpen = true;

    // Tema por defecto si todavía no existe preferencia guardada
    private bool _isDarkMode;

    private bool _themeLoaded;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        try
        {
            var savedTheme =
                await JS.InvokeAsync<bool?>("nldmapTheme.get");

            if (savedTheme.HasValue)
            {
                _isDarkMode = savedTheme.Value;
            }
        }
        catch (JSException)
        {
            // Si localStorage no está disponible,
            // se conserva el tema por defecto.
        }

        _themeLoaded = true;

        await InvokeAsync(StateHasChanged);
    }

    private void ToggleDrawer()
    {
        _drawerOpen = !_drawerOpen;
    }

    private async Task ToggleTheme()
    {
        _isDarkMode = !_isDarkMode;

        if (!_themeLoaded)
            return;

        try
        {
            await JS.InvokeVoidAsync(
                "nldmapTheme.set",
                _isDarkMode
            );
        }
        catch (JSException)
        {
            // El tema sigue funcionando en la pestaña actual.
        }
    }
}
