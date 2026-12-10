using MongoDB.Bson;
using MongoDB.Driver;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Reports.Contributions;

namespace NLDMAP.Infrastructure.Reports;

internal sealed class MongoSightingStore(IMongoDatabase database, MongoPublishedReportStore published) : ISightingStore
{
    private readonly IMongoCollection<BsonDocument> contributions = database.GetCollection<BsonDocument>("aportaciones");
    private static readonly FilterDefinitionBuilder<BsonDocument> Filters = Builders<BsonDocument>.Filter;

    public Task<SearchSheet?> GetSheetAsync(string folio, CancellationToken cancellation) =>
        published.GetSheetAsync(folio, cancellation);

    public async Task<IReadOnlyList<PublishedReport>> ListAsync(CancellationToken cancellation)
    {
        var rows = await published.Find(MongoPublishedReportStore.AcceptsSightings()).SortByDescending(row => row["fechaRegistro"])
            .Limit(100).Project(Builders<BsonDocument>.Projection.Include("municipio").Include("estado")).ToListAsync(cancellation);
        return rows.Select(MongoPublishedReportStore.ReadSummary).ToArray();
    }

    public async Task<PageResult<SightingSubmission>> GetMineAsync(string actorId, int page)
    {
        const int pageSize = 20;
        var mine = Filters.Eq("idUsuario", actorId);
        var total = checked((int)await contributions.CountDocumentsAsync(mine));
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling((double)total / pageSize)));
        var projection = Builders<BsonDocument>.Projection.Include("folioReporte").Include("fechaRegistro")
            .Include("estadoRevision.nombre");
        var rows = await contributions.Find(mine).SortByDescending(r => r["fechaRegistro"]).ThenBy(r => r["_id"])
            .Skip((page - 1) * pageSize).Limit(pageSize).Project(projection).ToListAsync();
        return new(rows.Select(row => new SightingSubmission(row["_id"].AsString, row["folioReporte"].AsString,
            row["fechaRegistro"].ToUniversalTime(), ChildText(row, "estadoRevision", "nombre") ?? "Sin validar")).ToArray(),
            total, page, pageSize);
    }

    public async Task<bool> SaveAsync(string actorId, SightingInput input, CancellationToken cancellation)
    {
        var (contributionId, folio, date, time, place, description, coordinates, image) = input;
        if (!await published.Find(MongoPublishedReportStore.AcceptsSightings(folio)).AnyAsync(cancellation))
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

    private static string? ChildText(BsonDocument row, string field, string child) =>
        row.GetValue(field, BsonNull.Value) is BsonDocument section &&
        section.GetValue(child, BsonNull.Value) is BsonString text ? text.Value : null;
}
