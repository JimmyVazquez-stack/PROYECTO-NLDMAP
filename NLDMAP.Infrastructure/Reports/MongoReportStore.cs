using MongoDB.Bson;
using MongoDB.Driver;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Reports;
using NLDMAP.Domain.Reports;

namespace NLDMAP.Infrastructure.Reports;

public sealed class MongoReportStore(IMongoDatabase database) : IReportStore
{
    private const int PageSize = 20;
    private readonly IMongoCollection<BsonDocument> reports = database.GetCollection<BsonDocument>("reportes");

    public async Task CreateAsync(Reporte report)
    {
        try
        {
            await reports.InsertOneAsync(ReportDocument.Write(report));
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            if (await GetAsync(report.Id, report.AutorId) is null)
                throw new AdministrationException("El folio ya existe. Recarga el formulario.");
        }
    }

    public async Task<PageResult<ReportRow>> GetPageAsync(string? authorId, int page, ReviewStage? stage = null, string? search = null)
    {
        var filter = AuthorFilter(authorId);
        if (stage.HasValue)
        {
            var f = Builders<BsonDocument>.Filter;
            var state = "estadoRevision.codigo";
            var reviewed = f.In(state, new[] { "aprobado", "rechazado", "revisado", "validado" })
                | f.Regex("EstadoRevision", new BsonRegularExpression("^(aprobado|rechazado|revisado|validado)$", "i"));
            var processing = f.In(state, new[] { "en_proceso", "en_revision", "necesita_correccion", "requiere_correccion" })
                | f.Regex("EstadoRevision", new BsonRegularExpression("^(en proceso|en revisión|necesita corrección)$", "i"));
            var published = f.Eq("estadoPublicacion", "publicado");
            filter &= stage.Value switch
            {
                ReviewStage.Published => published,
                ReviewStage.Reviewed => reviewed & !published,
                ReviewStage.InProgress => processing & !published,
                _ => !(reviewed | processing | published)
            };
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var f = Builders<BsonDocument>.Filter;
            var fields = new[] { "folioInterno", "_id", "descripcionPersona.nombres", "descripcionPersona.primerApellido",
                "descripcionPersona.segundoApellido", "descripcionPersona.apodos", "Persona.Nombres", "Persona.PrimerApellido",
                "Persona.SegundoApellido", "Persona.Apodos" };
            foreach (var word in (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var pattern = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(word), "i");
                filter &= f.Or(fields.Select(field => f.Regex(field, pattern)));
            }
        }
        var total = checked((int)await reports.CountDocumentsAsync(filter));
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling((double)total / PageSize)));
        var documents = await reports.Aggregate().Match(filter)
            .AppendStage<BsonDocument>(new BsonDocument("$addFields", new BsonDocument("fechaOrden",
                new BsonDocument("$ifNull", new BsonArray { "$fechaRegistro", "$RegistradoUtc" }))))
            .Sort(Builders<BsonDocument>.Sort.Descending("fechaOrden").Ascending("_id"))
            .Skip((page - 1) * PageSize).Limit(PageSize).ToListAsync();

        var rows = documents.Select(document =>
        {
            var report = ReportDocument.Read(document);
            var name = string.Join(" ", new[] { report.Persona.Nombres, report.Persona.PrimerApellido, report.Persona.SegundoApellido }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            return new ReportRow(report.Id, report.RegistradoUtc, report.EstadoRevision,
                name.Length > 0 ? name : report.Persona.Apodos ?? "Sin nombre registrado",
                report.Ubicacion.Municipio, report.Ubicacion.Estado, report.Reportante?.NombreCompleto,
                ReadText(document, "estadoPublicacion") == "publicado" ? "Publicado" : "Sin publicar");
        }).ToArray();

        return new PageResult<ReportRow>(rows, total, page, PageSize);
    }

    public async Task<Reporte?> GetAsync(string id, string? authorId)
    {
        var filters = Builders<BsonDocument>.Filter;
        var identifier = filters.Eq("folioInterno", id) | filters.Eq("_id", id);
        if (Guid.TryParse(id, out var reportId))
            identifier |= filters.Eq("_id", new BsonBinaryData(reportId, GuidRepresentation.Standard));

        var filter = AuthorFilter(authorId) & identifier;
        var document = await reports.Find(filter).FirstOrDefaultAsync();
        return document is null ? null : ReportDocument.Read(document);
    }

    public async Task<IReadOnlyList<AnalysisReport>> GetAnalysisAsync(bool includeLocalExamples)
    {
        var filters = Builders<BsonDocument>.Filter;
        var filter = filters.Eq("estadoRevision.codigo", "aprobado");
        if (includeLocalExamples)
            filter |= filters.Eq("idUsuario", "nldmap-pruebas-locales") &
                filters.Regex("hechos.descripcionHechos", new BsonRegularExpression("^REPORTE FICTICIO DE PRUEBA "));

        var projection = Builders<BsonDocument>.Projection.Include("folioInterno")
            .Include("hechos.fechaHechos").Include("ubicacion.coordenadas").Include("ubicacion.municipio")
            .Include("catalogos.municipio").Include("catalogos.circunstancia");
        var documents = await reports.Find(filter).Project<BsonDocument>(projection).ToListAsync();
        return documents.Select(ReportDocument.ReadAnalysis).ToArray();
    }

    public async Task<IReadOnlyList<ReportMapPoint>> GetMapAsync(bool publicOnly, string? authorId, string? contributorId = null)
    {
        var filters = Builders<BsonDocument>.Filter;
        var filter = filters.Type("ubicacion.coordenadas", BsonType.Document);
        if (publicOnly)
        {
            filter &= filters.Eq("consentimiento", true)
                & filters.Eq("estadoRevision.codigo", "aprobado")
                & filters.Eq("estadoPublicacion", "publicado");
        }
        else
        {
            filter &= AuthorFilter(authorId);
        }

        var projection = Builders<BsonDocument>.Projection
            .Include("ubicacion.coordenadas").Include("ubicacion.estado").Include("catalogos.municipio").Exclude("_id");
        if (!publicOnly)
        {
            projection = projection.Include("descripcionPersona.nombres")
                .Include("descripcionPersona.primerApellido").Include("descripcionPersona.segundoApellido");
        }

        if (publicOnly && contributorId is not null)
            projection = projection.Include("idUsuario").Include("AutorId").Include("folioInterno");

        const int limit = 1000;
        var documents = await reports.Find(filter).Project(projection)
            .Sort(Builders<BsonDocument>.Sort.Descending("fechaRegistro").Ascending("_id"))
            .Limit(limit).ToListAsync();

        var points = new List<ReportMapPoint>();
        foreach (var row in documents)
        {
            var location = row["ubicacion"].AsBsonDocument;
            if (ReportDocument.ReadCoordinates(location) is not { } point)
                continue;

            var catalogs = row.GetValue("catalogos", BsonNull.Value) as BsonDocument;
            var municipality = ReadText(catalogs, "municipio");
            var state = ReadText(location, "estado");
            if (publicOnly)
            {
                var owner = ReportDocument.ReadIdentifier(row, "idUsuario");
                if (owner.Length == 0)
                    owner = ReportDocument.ReadIdentifier(row, "AutorId");
                var isMine = contributorId is not null && string.Equals(owner, contributorId, StringComparison.OrdinalIgnoreCase);
                var folio = contributorId is not null && owner.Length > 0 &&
                    !isMine
                    ? ReadText(row, "folioInterno") : null;
                points.Add(new ReportMapPoint(Math.Round(point.Latitud, 3), Math.Round(point.Longitud, 3),
                    municipality, state, ContributionFolio: string.IsNullOrWhiteSpace(folio) ? null : folio, IsMine: isMine));
            }
            else
            {
                var person = row.GetValue("descripcionPersona", BsonNull.Value) as BsonDocument;
                var name = string.Join(" ", new[] { ReadText(person, "nombres"),
                    ReadText(person, "primerApellido"), ReadText(person, "segundoApellido") }
                    .Where(part => !string.IsNullOrWhiteSpace(part)));
                points.Add(new ReportMapPoint(point.Latitud, point.Longitud, municipality, state,
                    name.Length == 0 ? null : name, IsMine: authorId is not null));
            }
        }

        return points;
    }

    private static string? ReadText(BsonDocument? row, string field) =>
        row?.GetValue(field, BsonNull.Value) is BsonString text ? text.Value : null;

    private static FilterDefinition<BsonDocument> AuthorFilter(string? authorId)
    {
        var filters = Builders<BsonDocument>.Filter;
        if (authorId is null)
            return filters.Empty;

        var filter = filters.Eq("AutorId", authorId) | filters.Eq("idUsuario", authorId);
        if (Guid.TryParse(authorId, out var author))
            filter |= filters.Eq("idUsuario", new BsonBinaryData(author, GuidRepresentation.Standard));

        return filter;
    }
}
