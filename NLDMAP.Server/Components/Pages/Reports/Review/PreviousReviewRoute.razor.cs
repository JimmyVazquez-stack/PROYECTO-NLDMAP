using Microsoft.AspNetCore.Components;

namespace NLDMAP.Server.Components.Pages.Reports.Review;

public partial class PreviousReviewRoute
{
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    protected override void OnInitialized()
    {
        var address = Navigation.ToAbsoluteUri(Navigation.Uri);
        Navigation.NavigateTo($"report-manager/reports/review{address.Query}{address.Fragment}", replace: true);
    }
}
