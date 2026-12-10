using Microsoft.Extensions.Configuration;
using MongoDB.Bson;
using MongoDB.Driver;
using Neo4j.Driver;

namespace NLDMAP.Infrastructure.Reports.Graph;

public sealed class ReportGraphSync(
    IMongoDatabase mongoDatabase,
    IDriver graphDriver,
    IConfiguration configuration)
{
    private const string SyncQuery = """
        UNWIND $reports AS row
        MERGE (r:Reporte {idReporte: row.idReporte})
        SET r.folioInterno = row.folioInterno

        WITH r, row
        OPTIONAL MATCH (r)-[anterior:SE_CLASIFICA_SEGUN]->(c:Circunstancia)
        WHERE row.tipoCircunstancia IS NULL OR c.tipo IS NULL OR c.tipo <> row.tipoCircunstancia
        DELETE anterior

        WITH DISTINCT r, row
        FOREACH (_ IN CASE WHEN row.tipoCircunstancia IS NULL THEN [] ELSE [1] END |
            MERGE (actual:Circunstancia {tipo: row.tipoCircunstancia})
            MERGE (r)-[:SE_CLASIFICA_SEGUN]->(actual)
        )

        WITH r, row
        OPTIONAL MATCH (r)-[mencion:MENCIONA_VEHICULO]->(previo:Vehiculo {idReporte: row.idReporte})
        WHERE row.vehiculo IS NULL
        DELETE mencion
        WITH DISTINCT r, row, previo
        FOREACH (_ IN CASE WHEN previo IS NOT NULL AND NOT EXISTS { MATCH (previo)--() }
                           THEN [1] ELSE [] END | DELETE previo)

        WITH DISTINCT r, row
        FOREACH (_ IN CASE WHEN row.vehiculo IS NULL THEN [] ELSE [1] END |
            MERGE (v:Vehiculo {idReporte: row.idReporte})
            SET v += row.vehiculo
            MERGE (r)-[:MENCIONA_VEHICULO]->(v)
        )
        RETURN count(*) AS procesados
        """;

    public async Task<int> RunAsync(CancellationToken cancellation = default)
    {
        var reports = mongoDatabase.GetCollection<BsonDocument>("reportes");
        var projection = Builders<BsonDocument>.Projection
            .Include("folioInterno")
            .Include("catalogos.circunstancia")
            .Include("Hechos.Circunstancia")
            .Include("vehiculo")
            .Include("DatosAdicionales");
        using var documents = await reports.Find(FilterDefinition<BsonDocument>.Empty, new FindOptions { BatchSize = 500 })
            .Project<BsonDocument>(projection).ToCursorAsync(cancellation);
        var database = configuration["Neo4j:Database"] ?? "neo4j";
        await using var session = graphDriver.AsyncSession(options => options.WithDatabase(database));
        var total = 0;
        while (await documents.MoveNextAsync(cancellation))
        {
            var rows = documents.Current.Select(ToGraphRow).ToArray();
            if (rows.Length == 0)
                continue;
            total += await session.ExecuteWriteAsync(async transaction =>
            {
                var cursor = await transaction.RunAsync(SyncQuery, new { reports = rows });
                return checked((int)(await cursor.SingleAsync())["procesados"].As<long>());
            });
        }
        return total;
    }

    private static Dictionary<string, object?> ToGraphRow(BsonDocument document)
    {
        var id = ReadId(document["_id"]);
        var folio = document.GetValue("folioInterno", BsonNull.Value) is BsonString text
            ? text.Value : id;
        var type = ReadType(document, "catalogos", "circunstancia")
            ?? ReadType(document, "Hechos", "Circunstancia");

        return new Dictionary<string, object?>
        {
            ["idReporte"] = id,
            ["folioInterno"] = folio,
            ["tipoCircunstancia"] = type,
            ["vehiculo"] = ReadVehicle(document)
        };
    }

    private static string? ReadType(BsonDocument document, string section, string field)
    {
        if (document.GetValue(section, BsonNull.Value) is BsonDocument value &&
            value.GetValue(field, BsonNull.Value) is BsonString type &&
            !string.IsNullOrWhiteSpace(type.Value))
            return type.Value.Trim();

        return null;
    }

    private static Dictionary<string, object?>? ReadVehicle(BsonDocument document)
    {
        var legacy = !document.Contains("vehiculo");
        var section = legacy ? "DatosAdicionales" : "vehiculo";
        if (document.GetValue(section, BsonNull.Value) is not BsonDocument vehicle)
            return null;

        string? Text(string current, string original)
        {
            var value = vehicle.GetValue(legacy ? original : current, BsonNull.Value);
            return value is BsonString text && !string.IsNullOrWhiteSpace(text.Value) ? text.Value : null;
        }

        var brand = Text("marca", "MarcaVehiculo");
        var model = Text("modelo", "ModeloVehiculo");
        var color = Text("color", "ColorVehiculo");
        var properties = new Dictionary<string, object?>
        {
            ["marca"] = brand,
            ["modelo"] = model,
            ["color"] = color,
            ["colorHex"] = Text("colorHex", "ColorHexVehiculo"),
            ["numeroPlaca"] = Text("numeroPlaca", "PlacaVehiculo"),
            ["ano"] = vehicle.GetValue(legacy ? "AnoVehiculo" : "ano", BsonNull.Value)
                is BsonInt32 year ? year.Value : (int?)null
        };
        if (properties.Values.All(value => value is null))
            return null;

        properties["marcaNormalizada"] = Normalize(brand);
        properties["modeloNormalizado"] = Normalize(model);
        properties["colorNormalizado"] = Normalize(color);
        return properties;
    }

    private static string? Normalize(string? value) => value is null ? null :
        string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    private static string ReadId(BsonValue value) => value switch
    {
        BsonBinaryData binary => binary.ToGuid(GuidRepresentation.Standard).ToString("D"),
        BsonString text => Guid.TryParse(text.Value, out var id) ? id.ToString("D") : text.Value,
        BsonObjectId id => id.Value.ToString(),
        _ => throw new InvalidOperationException($"Tipo de identificador no compatible: {value.BsonType}.")
    };
}
