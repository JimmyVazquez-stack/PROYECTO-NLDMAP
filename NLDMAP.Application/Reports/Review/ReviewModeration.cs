using NLDMAP.Application.Administration;
using NLDMAP.Application.Security;

namespace NLDMAP.Application.Reports;

public sealed class ReviewModeration(ICurrentActor current, IAdministrationStore administration, IReportReviewStore store)
{
    public async Task<ReviewDecision> OpenAsync(string folio)
    {
        var access = await administration.GetAccessAsync(await current.GetAsync());
        AdministrationRules.RequirePermission(access, PermissionNames.ReportsRead);
        var view = await store.OpenAsync(folio);
        return view with { CanAct = access.IsAdministrator || access.IsReportManager };
    }

    private async Task<(ReviewDecision View, string Reviewer)> RequireDecisionAsync(ReviewDecision original, ReviewAction action)
    {
        var actor = await current.GetAsync();
        var access = await administration.GetAccessAsync(actor);
        AdministrationRules.RequirePermission(access, PermissionNames.ReportsRead);
        if (!access.IsAdministrator && !access.IsReportManager)
            throw new AdministrationException("Tu cuenta no puede decidir sobre el reporte.");

        var view = await store.OpenAsync(original.Report.Id);
        if (view.Version != original.Version || view.Published)
            throw new AdministrationException("El reporte cambió. Vuelve a abrirlo para continuar.");
        if (action == ReviewAction.Publish ? !view.Validated || !view.Report.AutorizaPublicacion : !view.Pending)
            throw new AdministrationException("El estado o la autorización de difusión impiden esta operación.");
        return (view, actor.UserId);
    }

    public async Task RequestAsync(ReviewDecision original, string reason, string[] fields)
    {
        var (view, reviewer) = await RequireDecisionAsync(original, ReviewAction.RequestCorrections);
        reason = reason.Trim();
        if (reason.Length is 0 or > 2000)
            throw new AdministrationException("Escribe el motivo (hasta 2000 caracteres).");
        var selected = view.Fields.Where(field => fields.Contains(field.Label)).Select(field => (field.Label, field.Value)).ToArray();
        if (selected.Length == 0 || selected.Length != fields.Length)
            throw new AdministrationException("Selecciona campos válidos.");
        await store.SaveAsync(view, new(ReviewAction.RequestCorrections, reviewer, reason, Corrections: selected));
    }

    public async Task ValidateAsync(ReviewDecision original, string[] approvedSections)
    {
        var (view, reviewer) = await RequireDecisionAsync(original, ReviewAction.Validate);
        var expected = view.Fields.Select(field => field.Section).ToHashSet();
        if (!expected.SetEquals(approvedSections))
            throw new AdministrationException("Aprueba todas las secciones antes de confirmar la validación.");
        await store.SaveAsync(view, new(ReviewAction.Validate, reviewer, ApprovedSections: expected.ToArray()));
    }

    public async Task PublishAsync(ReviewDecision original)
    {
        var (view, reviewer) = await RequireDecisionAsync(original, ReviewAction.Publish);
        await store.SaveAsync(view, new(ReviewAction.Publish, reviewer));
    }
}
