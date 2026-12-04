using Microsoft.AspNetCore.Components;
using NLDMAP.Application.Reports;

namespace NLDMAP.Server.Components.Pages.Admin.Reports.Review;

public partial class CorrectionPanel
{
    [Parameter, EditorRequired] public ReviewDecision Review { get; set; } = default!;
    [Parameter] public bool Busy { get; set; }
    [Parameter] public EventCallback Cancel { get; set; }
    [Parameter] public EventCallback<(string Reason, string[] Fields)> Send { get; set; }
    [Parameter] public EventCallback<string[]> Approve { get; set; }
    private readonly HashSet<string> approved = new();
    private readonly HashSet<string> selected = new();
    private string reason = "";
    private int step;
    private IGrouping<string,(string Section,string Label,string? Value)>[] groups = [];

    protected override void OnParametersSet() => groups = Review.Fields.GroupBy(f => f.Section).ToArray();
    private static string Display(string? value) => string.IsNullOrWhiteSpace(value) ? "Sin registrar" : value;
    private void Select(string section, string label, bool check)
    {
        approved.Remove(section);
        if (check) selected.Add(label);
        else selected.Remove(label);
    }
    private Task Submit() => Send.InvokeAsync((reason, selected.ToArray()));
}
