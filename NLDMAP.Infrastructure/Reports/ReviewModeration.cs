using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using MongoDB.Bson;
using MongoDB.Driver;
using NLDMAP.Application.Administration;
using NLDMAP.Application.Reports;
using NLDMAP.Application.Security;
using NLDMAP.Infrastructure.Persistence;

namespace NLDMAP.Infrastructure.Reports;

public sealed class ReviewModeration(IMongoDatabase database, ICurrentActor current, IAdministrationStore administration,
    IDbContextFactory<ApplicationDbContext> accounts)
{
    private readonly IMongoCollection<BsonDocument> reports = database.GetCollection<BsonDocument>("reportes");

    private async Task<(ReviewDecision View, BsonDocument Row, string Manager)> Load(string folio)
    {
        var actor = await current.GetAsync();
        var access = await administration.GetAccessAsync(actor);
        AdministrationRules.RequirePermission(access, PermissionNames.ReportsRead);
        await using var db = await accounts.CreateDbContextAsync();
        var manager = access.IsAdministrator || await (from membership in db.UserRoles
            join role in db.Roles on membership.RoleId equals role.Id
            where membership.UserId == actor.UserId && role.NormalizedName == "GESTOR DE REPORTES" select role.Id).AnyAsync();
        var f = Builders<BsonDocument>.Filter;
        var filter = f.Eq("folioInterno", folio) | f.Eq("_id", folio);
        if (Guid.TryParse(folio, out var uuid)) filter |= f.Eq("_id", new BsonBinaryData(uuid, GuidRepresentation.Standard));
        var row = await reports.Find(filter).FirstOrDefaultAsync() ?? throw new AdministrationException("Reporte no disponible.");
        var report = ReportDocument.Read(row);
        var code = (row.GetValue("estadoRevision", BsonNull.Value) as BsonDocument)?.GetValue("codigo", BsonNull.Value);
        var legacy = row.Contains("RegistradoUtc");
        var pending = code == "pendiente" || code == "sin_validar" || legacy && report.EstadoRevision is ("Pendiente de revisión" or "Pendiente" or "Sin validar");
        var validated = code == "aprobado" || code == "validado" || legacy && report.EstadoRevision is ("Validado" or "Aprobado");
        var person = row.GetValue("descripcionPersona", BsonNull.Value) as BsonDocument;
        var description = legacy ? report.Persona.RasgosFisicos : person?.GetValue("descripcionIdentificativa", BsonNull.Value) is BsonString text ? text.Value : null;
        return (new(report, Convert.ToHexString(SHA256.HashData(row.ToBson())), manager, pending, validated,
            row.GetValue("estadoPublicacion", "") == "publicado", description), row, actor.UserId);
    }

    public async Task<ReviewDecision> OpenAsync(string folio) => (await Load(folio)).View;

    public Task RequestAsync(ReviewDecision view, string reason, string[] fields) => Save(view, reason, fields, false);
    public Task ValidateAsync(ReviewDecision view, string[] approvedSections) => Save(view, "", null, false, approvedSections);
    public Task PublishAsync(ReviewDecision view) => Save(view, "", null, true);

    private async Task Save(ReviewDecision original, string reason, string[]? fields, bool publish, string[]? approvedSections = null)
    {
        var (view, row, manager) = await Load(original.Report.Id);
        if (!view.CanAct) throw new AdministrationException("Tu cuenta no puede decidir sobre el reporte.");
        if (view.Version != original.Version || view.Published)
            throw new AdministrationException("El reporte cambió. Vuelve a abrirlo para continuar.");
        if (publish ? !view.Validated || !view.Report.AutorizaPublicacion : !view.Pending)
            throw new AdministrationException("El estado o la autorización de difusión impiden esta operación.");
        reason = reason.Trim();
        if (fields != null && (reason.Length is 0 or > 2000)) throw new AdministrationException("Escribe el motivo (hasta 2000 caracteres).");
        var audit = new BsonDocument { ["gestorId"] = manager, ["fecha"] = DateTime.UtcNow };
        if (fields != null) audit["motivo"] = reason;
        if (!publish && fields == null)
        {
            var expected = view.Fields.Select(f => f.Section).ToHashSet();
            if (approvedSections == null || !expected.SetEquals(approvedSections))
                throw new AdministrationException("Aprueba todas las secciones antes de confirmar la validación.");
            audit["seccionesAprobadas"] = new BsonArray(expected);
        }
        if (fields != null)
        {
            var selected = view.Fields.Where(f => fields.Contains(f.Label)).ToArray();
            if (selected.Length == 0 || selected.Length != fields.Length) throw new AdministrationException("Selecciona campos válidos.");
            audit["campos"] = new BsonArray(selected.Select(f => new BsonDocument { ["campo"] = f.Label, ["valorVigente"] = (BsonValue?)f.Value ?? BsonNull.Value }));
        }
        var replacement = row.DeepClone().AsBsonDocument;
        if (row.Contains("RegistradoUtc"))
        {
            replacement = ReportDocument.Write(view.Report);
            replacement["_id"] = row["_id"];
            foreach (var entry in row.Where(e => char.IsLower(e.Name[0]) && !replacement.Contains(e.Name))) replacement.Add(entry);
        }
        replacement["estadoRevision"] = new BsonDocument {
            ["codigo"] = fields == null ? "aprobado" : "necesita_correccion",
            ["nombre"] = fields == null ? "Validado" : "Necesita corrección" };
        replacement[publish ? "autorizacionPublicacion" : fields == null ? "validacionGestor" : "observacionesRevision"] = audit;
        if (publish) replacement["estadoPublicacion"] = "publicado";
        var same = new BsonDocument("$expr", new BsonDocument("$eq", new BsonArray { "$$ROOT", new BsonDocument("$literal", row) }));
        var written = await reports.ReplaceOneAsync(Builders<BsonDocument>.Filter.Eq("_id", row["_id"]) & same, replacement);
        if (written.ModifiedCount != 1) throw new AdministrationException("Otro gestor modificó el reporte. Vuelve a abrirlo.");
    }
}
