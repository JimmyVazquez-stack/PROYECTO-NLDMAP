using MongoDB.Bson;
using MongoDB.Driver;
using NLDMAP.Domain.Reports;

namespace NLDMAP.Server.Components.Pages.Reports.Contributions;

internal sealed class PublishedSightingStore(IMongoDatabase database)
{
    private readonly IMongoCollection<BsonDocument> reports = database.GetCollection<BsonDocument>("reportes");
    private readonly IMongoCollection<BsonDocument> contributions = database.GetCollection<BsonDocument>("aportaciones");
    private static readonly FilterDefinitionBuilder<BsonDocument> Filters = Builders<BsonDocument>.Filter;
    private static readonly FilterDefinition<BsonDocument> Published =
        Filters.Eq("consentimiento", true) & Filters.Eq("estadoRevision.codigo", "aprobado") &
        Filters.Eq("estadoPublicacion", "publicado") & Filters.Type("folioInterno", BsonType.String);

    private static readonly ProjectionDefinition<BsonDocument> Summary = Builders<BsonDocument>.Projection
        .Include("folioInterno").Include("catalogos.municipio").Include("ubicacion.estado").Exclude("_id");

    internal static string DetailUrl(string folio) => $"/reports/published?report={Uri.EscapeDataString(folio)}";

    internal sealed record SearchSheet(PublishedReport Report, string Name, string? Description, string? Date);

    internal async Task<SearchSheet?> GetSheetAsync(string folio)
    {
        var projection = Summary.Include("descripcionPersona.nombres").Include("descripcionPersona.primerApellido")
            .Include("descripcionPersona.segundoApellido").Include("descripcionPersona.descripcionIdentificativa")
            .Include("hechos.fechaHechos");
        var row = await reports.Find(Published & Filters.Eq("folioInterno", folio))
            .Project<BsonDocument>(projection).FirstOrDefaultAsync();
        if (row is null)
            return null;

        var name = string.Join(" ", new[] { "nombres", "primerApellido", "segundoApellido" }
            .Select(field => ChildText(row, "descripcionPersona", field)).Where(value => !string.IsNullOrWhiteSpace(value)));
        var date = (row.GetValue("hechos", BsonNull.Value) as BsonDocument)?.GetValue("fechaHechos", BsonNull.Value);
        return new(Read(row), name, ChildText(row, "descripcionPersona", "descripcionIdentificativa"),
            date is BsonDateTime day ? day.ToUniversalTime().ToString("dd/MM/yyyy") : null);
    }

    internal static string CaptureUrl(string folio) => $"/reports/sightings/new?report={Uri.EscapeDataString(folio)}";

    internal async Task<IReadOnlyList<PublishedReport>> ListAsync(CancellationToken cancellation)
    {
        var rows = await reports.Find(Published).SortByDescending(row => row["fechaRegistro"])
            .Limit(100).Project<BsonDocument>(Summary).ToListAsync(cancellation);
        return rows.Select(Read).ToArray();
    }

    internal async Task<PublishedReport?> FindAsync(string folio, CancellationToken cancellation)
    {
        var row = await reports.Find(Published & Filters.Eq("folioInterno", folio))
            .Project<BsonDocument>(Summary).FirstOrDefaultAsync(cancellation);
        return row is null ? null : Read(row);
    }

    internal async Task<bool> SaveAsync(string folio, string actorId, string contributionId, DateTime date, TimeSpan? time,
        string place, string description, CoordenadasReporte coordinates, SightingImage? image, CancellationToken cancellation)
    {
        if (await FindAsync(folio, cancellation) is null)
            return false;

        var fields = Builders<BsonDocument>.Update;
        var update = fields
            .SetOnInsert("folioReporte", folio)
            .SetOnInsert("idUsuario", actorId)
            .SetOnInsert("tipo", "avistamiento")
            .SetOnInsert("estadoRevision", new BsonDocument { ["codigo"] = "sin_validar", ["nombre"] = "Sin validar" })
            .SetOnInsert("fechaRegistro", DateTime.UtcNow)
            .SetOnInsert("fechaObservacion", date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))
            .SetOnInsert("horaAproximada", time is { } hour ? new BsonString(hour.ToString(@"hh\:mm")) : (BsonValue)BsonNull.Value)
            .SetOnInsert("lugar", place)
            .SetOnInsert("descripcion", description)
            .SetOnInsert("coordenadas", new BsonDocument { ["latitud"] = coordinates.Latitud, ["longitud"] = coordinates.Longitud })
            .SetOnInsert("imagen", image is null ? (BsonValue)BsonNull.Value : new BsonDocument
            {
                ["nombre"] = image.Name, ["tipo"] = image.ContentType, ["contenido"] = new BsonBinaryData(image.Bytes)
            });

        await contributions.UpdateOneAsync(Filters.Eq("_id", contributionId) & Filters.Eq("idUsuario", actorId) &
            Filters.Eq("folioReporte", folio), update, new UpdateOptions { IsUpsert = true }, cancellation);
        return true;
    }

    private static PublishedReport Read(BsonDocument row) => new(
        row["folioInterno"].AsString, ChildText(row, "catalogos", "municipio"), ChildText(row, "ubicacion", "estado"));

    private static string? ChildText(BsonDocument row, string field, string child) =>
        row.GetValue(field, BsonNull.Value) is BsonDocument section &&
        section.GetValue(child, BsonNull.Value) is BsonString text ? text.Value : null;

    internal sealed record PublishedReport(string Folio, string? Municipality, string? State)
    {
        internal string Location => string.Join(", ", new[] { Municipality, State }.Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    internal sealed record SightingImage(string Name, string ContentType, byte[] Bytes);
}
