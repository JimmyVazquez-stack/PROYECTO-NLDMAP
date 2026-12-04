using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Authorization;
using NLDMAP.Application.Security;
using Microsoft.JSInterop;
using MudBlazor;
using NLDMAP.Server.Theming;

namespace NLDMAP.Server.Components.Layout.Admin;

public partial class AdministrationLayout
{
    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    [CascadingParameter]
    private Task<Microsoft.AspNetCore.Components.Authorization.AuthenticationState> Session { get; set; } = default!;

    private string homeUrl = "/Admin";

    [Inject] private IAuthorizationService Authorization { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    private bool canReadReports, canAnalyzeReports, reportsExpanded;
    private string? previousPath;

    protected override async Task OnParametersSetAsync()
    {
        var user = (await Session).User;
        homeUrl = NLDMAP.Server.Security.Authentication.StaffHome.For(user);
        canReadReports = (await Authorization.AuthorizeAsync(user, PermissionNames.ReportsRead)).Succeeded;
        canAnalyzeReports = (await Authorization.AuthorizeAsync(user, PermissionNames.ReportsAnalyze)).Succeeded;

        var path = Navigation.ToAbsoluteUri(Navigation.Uri).AbsolutePath.TrimEnd('/').ToLowerInvariant();
        if (path != previousPath)
        {
            if (path is "/admin/reports" or "/admin/reportes" or "/admin/reports/review" or
                "/reports/review" or "/report-manager/reports/review" or "/admin/analisis/reportes")
                reportsExpanded = true;
            previousPath = path;
        }
    }

    private bool _drawerOpen = true;

    // Tema por defecto si todavía no existe preferencia guardada
    private bool _isDarkMode = true;

    private bool _themeLoaded;

    private readonly MudTheme _theme = NldmapTheme.Create();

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