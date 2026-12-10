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
        return view with { CanAct = access.Allows(PermissionNames.ReportsReview) };
    }

    private async Task<(ReviewDecision View, string Reviewer)> RequireDecisionAsync(ReviewDecision original, ReviewAction action)
    {
        var actor = await current.GetAsync();
        var access = await administration.GetAccessAsync(actor);
        AdministrationRules.RequirePermission(access, PermissionNames.ReportsRead);
        AdministrationRules.RequirePermission(access, PermissionNames.ReportsReview);

        var view = await store.OpenAsync(original.Report.Id);
        if (view.Version != original.Version || view.Published != (action == ReviewAction.UpdatePublication))
            throw new AdministrationException("El reporte cambió. Vuelve a abrirlo para continuar.");
        if (action is ReviewAction.Publish or ReviewAction.UpdatePublication
            ? !view.Validated || !view.Report.AutorizaPublicacion : !view.Pending)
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

    public async Task PublishAsync(ReviewDecision original, PublicationContent content)
    {
        var (view, reviewer) = await RequireDecisionAsync(original, ReviewAction.Publish);
        await store.SaveAsync(view, new(ReviewAction.Publish, reviewer, Publication: ValidatePublication(content)));
    }

    public async Task UpdatePublicationAsync(ReviewDecision original, PublicationContent content, string? reason)
    {
        var (view, reviewer) = await RequireDecisionAsync(original, ReviewAction.UpdatePublication);
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new AdministrationException("Indica por qué es necesario actualizar la ficha (hasta 500 caracteres).");

        await store.SaveAsync(view, new(ReviewAction.UpdatePublication, reviewer, reason.Trim(),
            Publication: ValidatePublication(content)));
    }

    private static PublicationContent ValidatePublication(PublicationContent content)
    {
        var name = content.Name.Trim();
        var description = content.Description?.Trim();
        if (name.Length > 362)
            throw new AdministrationException("El nombre público admite hasta 362 caracteres.");
        if (description?.Length > 2000)
            throw new AdministrationException("La descripción pública admite hasta 2000 caracteres.");
        return content with { Name = name, Description = string.IsNullOrEmpty(description) ? null : description };
    }
}
