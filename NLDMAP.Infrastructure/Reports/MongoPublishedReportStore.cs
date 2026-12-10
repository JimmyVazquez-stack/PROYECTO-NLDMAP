using System.Globalization;
using MongoDB.Bson;
using MongoDB.Driver;
using NLDMAP.Application.Reports;
using NLDMAP.Application.Reports.Contributions;
using NLDMAP.Domain.Reports;

namespace NLDMAP.Infrastructure.Reports;

internal sealed class MongoPublishedReportStore(IMongoDatabase database)
{
    private static readonly FilterDefinitionBuilder<BsonDocument> Filters = Builders<BsonDocument>.Filter;
    private static readonly ProjectionDefinitionBuilder<BsonDocument> Projections = Builders<BsonDocument>.Projection;
    internal static readonly FilterDefinition<BsonDocument> Eligible = Filters.Eq("consentimiento", true)
        & Filters.Eq("estadoRevision.codigo", "aprobado") & Filters.Eq("estadoPublicacion", "publicado");
    private readonly IMongoCollection<BsonDocument> sheets = database.GetCollection<BsonDocument>("fichas_publicadas");

    private static FilterDefinition<BsonDocument> ByFolio(string folio) => Filters.Eq("_id", folio);

    internal static FilterDefinition<BsonDocument> AcceptsSightings(string? folio = null) =>
        Filters.Ne("esDemostracion", true) & (folio is null ? Filters.Empty : ByFolio(folio));

    internal IFindFluent<BsonDocument, BsonDocument> Find(FilterDefinition<BsonDocument> filter) => sheets.Find(filter);

    internal Task<long> CountAsync() => sheets.CountDocumentsAsync(Filters.Empty);

    internal Task<bool> HasRevisionAsync(string folio, long revision) =>
        sheets.Find(ByFolio(folio) & Filters.Gte("revision", revision)).AnyAsync();

    internal async Task<byte[]?> GetPhotoAsync(string folio, int index, CancellationToken cancellation)
    {
        var row = await sheets.Find(ByFolio(folio)).Project(Projections.Slice("fotografias", index, 1))
            .FirstOrDefaultAsync(cancellation);
        return row is null ? null : ReportDocument.ReadPhotos(row).FirstOrDefault();
    }

    internal async Task<SearchSheet?> GetSheetAsync(string folio, CancellationToken cancellation)
    {
        var row = await sheets.Find(ByFolio(folio)).Project(Projections.Exclude("fotografias")).FirstOrDefaultAsync(cancellation);
        return row is null ? null : new(ReadSummary(row), Text(row, "nombre") ?? "",
            Text(row, "descripcion"), Text(row, "fechaHechos"), row["cantidadFotografias"].AsInt32, row["esDemostracion"].AsBoolean);
    }

    internal static PublishedReport ReadSummary(BsonDocument row) =>
        new(row["_id"].AsString, Text(row, "municipio"), Text(row, "estado"));

    internal async Task<IReadOnlyList<ReportMapPoint>> GetMapAsync(IReadOnlySet<string>? ownFolios)
    {
        var rows = await sheets.Find(Filters.Type("coordenadas", BsonType.Document))
            .Sort(Builders<BsonDocument>.Sort.Descending("fechaRegistro").Ascending("_id"))
            .Project(Projections.Exclude("fotografias")).ToListAsync();
        return rows.Select(row =>
        {
            var folio = row["_id"].AsString;
            var point = row["coordenadas"].AsBsonDocument;
            return new ReportMapPoint(point["latitud"].AsDouble, point["longitud"].AsDouble,
                Text(row, "municipio"), Text(row, "estado"), Text(row, "nombre"), folio,
                ownFolios?.Contains(folio) == true,
                new ReportMapDetails(Text(row, "descripcion"), Text(row, "fechaHechos"),
                    Number(row, "edadAlMomento"), Number(row, "estaturaCm")),
                Text(row, "sexo"), row["esDemostracion"].AsBoolean,
                row["cantidadFotografias"].AsInt32 > 0 ? folio : null, IsPublished: true);
        }).ToArray();
    }

    internal async Task WriteAsync(Reporte report, PublicationContent content, bool demo, long revision,
        CancellationToken cancellation = default)
    {
        var age = AgeAtEvent(report.Persona.FechaNacimiento, report.Hechos.Fecha);
        var coordinates = content.ShowMapPin && report.Ubicacion.Coordenadas is { } point
            ? new BsonDocument { ["latitud"] = Math.Round(point.Latitud, 3), ["longitud"] = Math.Round(point.Longitud, 3) }
            : (BsonValue)BsonNull.Value;
        var photos = content.ShowPhotos ? report.Fotografias : [];
        var sheet = new BsonDocument
        {
            ["_id"] = report.Id,
            ["revision"] = revision,
            ["nombre"] = content.Name,
            ["descripcion"] = Value(content.Description),
            ["fechaHechos"] = Value(report.Hechos.Fecha?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)),
            ["edadAlMomento"] = age is { } years ? new BsonInt32(years) : BsonNull.Value,
            ["estaturaCm"] = report.Persona.EstaturaCm is > 0 and var height ? new BsonInt32(height) : BsonNull.Value,
            ["sexo"] = Value(report.Persona.Sexo),
            ["municipio"] = Value(report.Ubicacion.Municipio),
            ["estado"] = Value(report.Ubicacion.Estado),
            ["coordenadas"] = coordinates,
            ["fechaRegistro"] = report.RegistradoUtc,
            ["esDemostracion"] = demo,
            ["cantidadFotografias"] = photos.Count,
            ["fotografias"] = new BsonArray(photos.Select(photo => new BsonBinaryData(photo)))
        };

        try
        {
            await sheets.ReplaceOneAsync(ByFolio(report.Id) & Filters.Lt("revision", revision), sheet,
                new ReplaceOptions { IsUpsert = true }, cancellation);
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // A retry or a concurrent reviewer may already have written this revision or a newer one.
            // If an older revision was inserted concurrently, apply this update before returning.
            await sheets.ReplaceOneAsync(ByFolio(report.Id) & Filters.Lt("revision", revision), sheet,
                cancellationToken: cancellation);
        }
    }

    internal static PublicationContent ReadContent(BsonDocument row, Reporte report)
    {
        if (row.GetValue("contenidoPublico", BsonNull.Value) is BsonDocument content)
            return new(content["nombre"].AsString, Text(content, "descripcion"),
                content["mostrarFotos"].AsBoolean, content["mostrarPin"].AsBoolean);

        return new(string.Join(" ", new[] { report.Persona.Nombres, report.Persona.PrimerApellido,
            report.Persona.SegundoApellido }.Where(name => !string.IsNullOrWhiteSpace(name))),
            report.Persona.RasgosFisicos, ShowPhotos: true, ShowMapPin: true);
    }

    internal static BsonDocument SaveContent(PublicationContent content) => new()
    {
        ["nombre"] = content.Name,
        ["descripcion"] = Value(content.Description),
        ["mostrarFotos"] = content.ShowPhotos,
        ["mostrarPin"] = content.ShowMapPin
    };

    private static int? AgeAtEvent(DateTime? birth, DateTime? eventDate)
    {
        if (birth is not { } born || eventDate is not { } day || day < born)
            return null;

        var age = day.Year - born.Year;
        if (day < born.AddYears(age))
            age--;
        return age <= 125 ? age : null;
    }

    private static BsonValue Value(string? value) => value is null ? BsonNull.Value : new BsonString(value);
    private static string? Text(BsonDocument row, string field) => row[field] is BsonString text ? text.Value : null;
    private static int? Number(BsonDocument row, string field) => row[field] is BsonInt32 number ? number.Value : null;
}
