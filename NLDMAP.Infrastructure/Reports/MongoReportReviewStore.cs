using System.Security.Cryptography;
using MongoDB.Bson;
using MongoDB.Driver;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Reports;

namespace NLDMAP.Infrastructure.Reports;

internal sealed class MongoReportReviewStore(IMongoDatabase database) : IReportReviewStore
{
    private readonly IMongoCollection<BsonDocument> reports = database.GetCollection<BsonDocument>("reportes");

    private async Task<BsonDocument> FindAsync(string folio)
    {
        var f = Builders<BsonDocument>.Filter;
        var filter = f.Eq("folioInterno", folio) | f.Eq("_id", folio);
        if (Guid.TryParse(folio, out var uuid)) filter |= f.Eq("_id", new BsonBinaryData(uuid, GuidRepresentation.Standard));
        return await reports.Find(filter).FirstOrDefaultAsync() ?? throw new AdministrationException("Reporte no disponible.");
    }

    private static string Version(BsonDocument row) => Convert.ToHexString(SHA256.HashData(row.ToBson()));

    public async Task<ReviewDecision> OpenAsync(string folio)
    {
        var row = await FindAsync(folio);
        var report = ReportDocument.Read(row);
        var code = (row.GetValue("estadoRevision", BsonNull.Value) as BsonDocument)?.GetValue("codigo", BsonNull.Value);
        var legacy = row.Contains("RegistradoUtc");
        var pending = code == "pendiente" || code == "sin_validar" || legacy && report.EstadoRevision is ("Pendiente de revisión" or "Pendiente" or "Sin validar");
        var validated = code == "aprobado" || code == "validado" || legacy && report.EstadoRevision is ("Validado" or "Aprobado");
        var person = row.GetValue("descripcionPersona", BsonNull.Value) as BsonDocument;
        var description = legacy ? report.Persona.RasgosFisicos : person?.GetValue("descripcionIdentificativa", BsonNull.Value) is BsonString text ? text.Value : null;
        return new(report, Version(row), false, pending, validated, row.GetValue("estadoPublicacion", "") == "publicado", description);
    }

    public async Task SaveAsync(ReviewDecision view, ReviewChange change)
    {
        var row = await FindAsync(view.Report.Id);
        if (Version(row) != view.Version)
            throw new AdministrationException("El reporte cambió. Vuelve a abrirlo para continuar.");

        var audit = new BsonDocument { ["gestorId"] = change.ReviewerId, ["fecha"] = DateTime.UtcNow };
        if (change.ApprovedSections is { } sections)
            audit["seccionesAprobadas"] = new BsonArray(sections);
        if (change.Corrections is { } corrections)
        {
            audit["motivo"] = change.Reason;
            audit["campos"] = new BsonArray(corrections.Select(field => new BsonDocument
            {
                ["campo"] = field.Label, ["valorVigente"] = (BsonValue?)field.Value ?? BsonNull.Value
            }));
        }
        var replacement = row.DeepClone().AsBsonDocument;
        if (row.Contains("RegistradoUtc"))
        {
            replacement = ReportDocument.Write(view.Report);
            replacement["_id"] = row["_id"];
            foreach (var entry in row.Where(e => char.IsLower(e.Name[0]) && !replacement.Contains(e.Name))) replacement.Add(entry);
        }
        replacement["estadoRevision"] = new BsonDocument {
            ["codigo"] = change.Action != ReviewAction.RequestCorrections ? "aprobado" : "necesita_correccion",
            ["nombre"] = change.Action != ReviewAction.RequestCorrections ? "Validado" : "Necesita corrección" };
        replacement[change.Action == ReviewAction.Publish ? "autorizacionPublicacion" : change.Action != ReviewAction.RequestCorrections ? "validacionGestor" : "observacionesRevision"] = audit;
        if (change.Action == ReviewAction.Publish) replacement["estadoPublicacion"] = "publicado";
        var same = new BsonDocument("$expr", new BsonDocument("$eq", new BsonArray { "$$ROOT", new BsonDocument("$literal", row) }));
        var written = await reports.ReplaceOneAsync(Builders<BsonDocument>.Filter.Eq("_id", row["_id"]) & same, replacement);
        if (written.ModifiedCount != 1) throw new AdministrationException("Otro gestor modificó el reporte. Vuelve a abrirlo.");
    }
}
