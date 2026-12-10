using MongoDB.Bson;
using MongoDB.Driver;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Reports;
using NLDMAP.Domain.Reports;

namespace NLDMAP.Infrastructure.Reports;

internal sealed class MongoReportStore(IMongoDatabase database, MongoPublishedReportStore published) : IReportStore
{
    private const int PageSize = 20;
    private static readonly string[] ValidatedStates = ["aprobado", "validado"];
    private static readonly string[] ReviewedStates = ["revisado", "rechazado", "necesita_correccion",
        "requiere_correccion", "necesita corrección", "requiere corrección"];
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

    public async Task<PageResult<ReportRow>> GetPageAsync(string? authorId, int page, MapReviewStatus? stage = null, string? search = null)
    {
        var filter = AuthorFilter(authorId);
        if (stage is { } reviewStatus)
            filter &= ReviewStatusFilter(reviewStatus);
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
                ReadText(document, "estadoPublicacion") == "publicado" ? "Publicado" : "Sin publicar",
                ReadMapReviewStatus(document));
        }).ToArray();

        return new PageResult<ReportRow>(rows, total, page, PageSize);
    }

    public async Task<Reporte?> GetAsync(string id, string? authorId)
    {
        var filter = AuthorFilter(authorId) & IdentifierFilter(id);
        var document = await reports.Find(filter).FirstOrDefaultAsync();
        return document is null ? null : ReportDocument.Read(document);
    }

    public async Task<OwnReportStatus?> GetOwnStatusAsync(string id, string authorId)
    {
        var projection = Builders<BsonDocument>.Projection.Include("folioInterno").Include("estadoRevision")
            .Include("EstadoRevision").Include("estadoPublicacion").Include("consentimiento").Include("ubicacion.coordenadas");
        var row = await reports.Find(AuthorFilter(authorId) & IdentifierFilter(id))
            .Project(projection).FirstOrDefaultAsync();
        if (row is null)
            return null;

        var revision = row.GetValue("estadoRevision", BsonNull.Value) as BsonDocument;
        return new(ReadText(row, "folioInterno") ?? ReportDocument.ReadIdentifier(row, "_id"),
            ReadText(revision, "nombre") ?? ReadText(row, "EstadoRevision") ?? "Pendiente de revisión",
            IsPublished(row), row.GetValue("ubicacion", BsonNull.Value) is BsonDocument location
                ? ReportDocument.ReadCoordinates(location) : null);
    }

    private static bool IsPublished(BsonDocument row) =>
        ReadText(row, "estadoPublicacion") == "publicado"
        && ReadText(row.GetValue("estadoRevision", BsonNull.Value) as BsonDocument, "codigo") == "aprobado"
        && row.GetValue("consentimiento", BsonNull.Value) is BsonBoolean { Value: true };

    private static FilterDefinition<BsonDocument> IdentifierFilter(string id)
    {
        var filters = Builders<BsonDocument>.Filter;
        var identifier = filters.Eq("folioInterno", id) | filters.Eq("_id", id);
        if (Guid.TryParse(id, out var reportId))
        {
            identifier |= filters.Eq("_id", new BsonBinaryData(reportId, GuidRepresentation.Standard))
                | filters.Eq("folioInterno", reportId.ToString("N").ToUpperInvariant());
        }
        return identifier;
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

    public Task<byte[]?> GetPublicPhotoAsync(string id, int index, CancellationToken cancellation) =>
        published.GetPhotoAsync(id, index, cancellation);

    public Task<long> CountPublicReportsAsync() => published.CountAsync();

    public async Task<IReadOnlyList<ReportMapPoint>> GetMapAsync(bool publicOnly, string? authorId, string? contributorId = null, bool includePerson = true)
    {
        var filters = Builders<BsonDocument>.Filter;
        if (publicOnly)
        {
            IReadOnlySet<string>? ownFolios = null;
            if (contributorId is not null)
            {
                var own = await reports.Find(AuthorFilter(contributorId) & MongoPublishedReportStore.Eligible)
                    .Project(Builders<BsonDocument>.Projection.Include("folioInterno")).ToListAsync();
                ownFolios = own.Select(row => ReadText(row, "folioInterno") ?? ReportDocument.ReadIdentifier(row, "_id"))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }
            return await published.GetMapAsync(ownFolios);
        }

        var filter = filters.Type("ubicacion.coordenadas", BsonType.Document) & AuthorFilter(authorId);
        var projection = Builders<BsonDocument>.Projection
            .Include("ubicacion.coordenadas").Include("ubicacion.estado").Include("catalogos.municipio")
            .Include("hechos.fechaHechos").Include("esDemostracion").Include("folioInterno")
            .Include("estadoRevision.codigo").Include("estadoRevision.nombre")
            .Include("EstadoRevision").Include("estadoPublicacion").Include("consentimiento");
        if (includePerson)
        {
            projection = projection.Include("catalogos.sexo").Include("descripcionPersona.nombres")
                .Include("descripcionPersona.primerApellido").Include("descripcionPersona.segundoApellido")
                .Include("descripcionPersona.descripcionIdentificativa").Include("descripcionPersona.fechaNacimiento")
                .Include("descripcionPersona.estaturaCm");
        }

        var query = reports.Find(filter).Project(projection)
            .Sort(Builders<BsonDocument>.Sort.Descending("fechaRegistro").Ascending("_id"));
        if (authorId is not null)
            query.Limit(1000);

        var documents = await query.ToListAsync();

        var points = new List<ReportMapPoint>();
        foreach (var row in documents)
        {
            var location = row["ubicacion"].AsBsonDocument;
            if (ReportDocument.ReadCoordinates(location) is not { } point)
                continue;

            var catalogs = row.GetValue("catalogos", BsonNull.Value) as BsonDocument;
            var municipality = ReadText(catalogs, "municipio");
            var state = ReadText(location, "estado");
            var person = row.GetValue("descripcionPersona", BsonNull.Value) as BsonDocument;
            var name = string.Join(" ", new[] { ReadText(person, "nombres"),
                ReadText(person, "primerApellido"), ReadText(person, "segundoApellido") }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            var details = ReadMapDetails(row, person);
            var isDemo = row.GetValue("esDemostracion", BsonNull.Value) is BsonBoolean { Value: true };
            points.Add(new ReportMapPoint(point.Latitud, point.Longitud, municipality, state,
                name, Folio: ReadText(row, "folioInterno") ?? ReportDocument.ReadIdentifier(row, "_id"),
                IsMine: authorId is not null, Details: details, Sexo: ReadText(catalogs, "sexo"), IsDemo: isDemo,
                IsPublished: IsPublished(row), ReviewStatus: ReadMapReviewStatus(row)));
        }

        return points;
    }

    private static FilterDefinition<BsonDocument> ReviewStatusFilter(MapReviewStatus status)
    {
        var published = MongoPublishedReportStore.Eligible;
        var validated = ReviewCodeFilter(ValidatedStates);
        var reviewed = ReviewCodeFilter(ReviewedStates);
        return status switch
        {
            MapReviewStatus.Published => published,
            MapReviewStatus.Validated => validated & !published,
            MapReviewStatus.Reviewed => reviewed & !published,
            _ => !(validated | reviewed | published)
        };
    }

    private static FilterDefinition<BsonDocument> ReviewCodeFilter(IEnumerable<string> states)
    {
        const string code = "estadoRevision.codigo";
        const string legacy = "EstadoRevision";
        var f = Builders<BsonDocument>.Filter;
        var hasCode = f.Type(code, BsonType.String);
        var hasLegacy = f.Type(legacy, BsonType.String);
        var pattern = new BsonRegularExpression(@"^\s*(" +
            string.Join("|", states.Select(System.Text.RegularExpressions.Regex.Escape)) + @")\s*$", "i");
        return f.Regex(code, pattern)
            | (!hasCode & f.Regex(legacy, pattern))
            | (!hasCode & !hasLegacy & f.Regex("estadoRevision.nombre", pattern));
    }

    private static MapReviewStatus ReadMapReviewStatus(BsonDocument row)
    {
        if (IsPublished(row))
            return MapReviewStatus.Published;

        var revision = row.GetValue("estadoRevision", BsonNull.Value) as BsonDocument;
        var status = ReadText(revision, "codigo") ?? ReadText(row, "EstadoRevision") ?? ReadText(revision, "nombre");
        var normalized = status?.Trim();
        if (ValidatedStates.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            return MapReviewStatus.Validated;
        return ReviewedStates.Contains(normalized, StringComparer.OrdinalIgnoreCase)
            ? MapReviewStatus.Reviewed : MapReviewStatus.Unvalidated;
    }

    private static ReportMapDetails ReadMapDetails(BsonDocument row, BsonDocument? person)
    {
        var events = row.GetValue("hechos", BsonNull.Value) as BsonDocument;
        var eventDay = ReadMapDate(events, "fechaHechos");
        var birthDay = ReadMapDate(person, "fechaNacimiento");
        int? age = null;
        if (eventDay is { } day && birthDay is { } born && day >= born)
        {
            var years = day.Year - born.Year;
            if (born.AddYears(years) > day)
                years--;
            if (years <= 125)
                age = years;
        }

        var height = person?.GetValue("estaturaCm", BsonNull.Value) is BsonInt32 { Value: > 0 } cm
            ? (int?)cm.Value : null;
        return new(ReadText(person, "descripcionIdentificativa"),
            eventDay?.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture), age, height);
    }

    private static DateOnly? ReadMapDate(BsonDocument? document, string field) =>
        document?.GetValue(field, BsonNull.Value) is BsonDateTime { IsValidDateTime: true } date
            ? DateOnly.FromDateTime(date.ToUniversalTime()) : null;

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
