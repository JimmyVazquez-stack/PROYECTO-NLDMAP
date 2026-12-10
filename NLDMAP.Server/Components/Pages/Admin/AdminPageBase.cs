using Microsoft.AspNetCore.Components;
using NLDMAP.Application.Administration;
using NLDMAP.Server.Components.Shared.Feedback;

namespace NLDMAP.Server.Components.Pages.Admin;

public abstract class AdminPageBase : OperationPageBase
{
    [Inject] protected AdministrationService Admin { get; set; } = default!;
    protected AdminAccess? Access { get; set; }

    protected override Task OnInitializedAsync() => RunAsync(async () =>
    {
        Access = await Admin.GetAccessAsync();
        await LoadAsync();
    });

    protected virtual Task LoadAsync() => Task.CompletedTask;
}
