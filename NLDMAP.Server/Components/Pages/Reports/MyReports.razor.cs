using System;
using System.Globalization;
using MudBlazor;

namespace NLDMAP.Server.Components.Pages.Reports;

public partial class MyReports
{
    private readonly MudTheme theme = NLDMAP.Server.Theming.NldmapTheme.CreatePublic();

    private static readonly CultureInfo MexicanSpanish =
        CultureInfo.GetCultureInfo("es-MX");

    private static readonly ContributionSubmission ExampleContribution = new(
        Folio: "AV-DEMO-028",
        ReportFolio: "NLD-DEMO-042",
        SubmittedOn: new DateOnly(2026, 11, 24),
        Type: "Avistamiento",
        Status: "Sin validar");

    private static readonly ReportSubmission ExampleReport = new(
        Folio: "NLD-DEMO-017",
        PersonName: "Persona de ejemplo",
        SubmittedOn: new DateOnly(2026, 11, 23),
        ReviewStatus: "Necesita corrección",
        PublicationStatus: "Sin publicar",
        SearchStatus: "En búsqueda",
        Observation: "Ejemplo: precisa el lugar donde se vio por última vez a la persona.");

    private bool showObservations;

    private void ToggleObservations()
    {
        showObservations = !showObservations;
    }

    private static string FormatDate(DateOnly date) =>
        date.ToString("d MMM yyyy", MexicanSpanish);

    private sealed record ContributionSubmission(
        string Folio,
        string ReportFolio,
        DateOnly SubmittedOn,
        string Type,
        string Status);

    private sealed record ReportSubmission(
        string Folio,
        string PersonName,
        DateOnly SubmittedOn,
        string ReviewStatus,
        string PublicationStatus,
        string SearchStatus,
        string Observation);
}