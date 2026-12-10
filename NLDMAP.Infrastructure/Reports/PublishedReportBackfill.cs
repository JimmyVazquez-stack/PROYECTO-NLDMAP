using MongoDB.Bson;
using MongoDB.Driver;

namespace NLDMAP.Infrastructure.Reports;

public sealed class PublishedReportBackfill(IMongoDatabase database)
{
    private readonly MongoPublishedReportStore published = new(database);

    public Task<int> RunAsync(CancellationToken cancellation) => RunAsync(demoOnly: false, cancellation);

    internal async Task<int> RunAsync(bool demoOnly, CancellationToken cancellation)
    {
        var filter = MongoPublishedReportStore.Eligible;
        if (demoOnly)
            filter &= Builders<BsonDocument>.Filter.Eq("esDemostracion", true);

        var reports = database.GetCollection<BsonDocument>("reportes");
        using var cursor = await reports.FindAsync(filter, new FindOptions<BsonDocument> { BatchSize = 10 }, cancellation);
        var count = 0;
        while (await cursor.MoveNextAsync(cancellation))
        {
            foreach (var row in cursor.Current)
            {
                var report = ReportDocument.Read(row);
                var revision = row.GetValue("revisionPublicacion", 0).ToInt64();
                var content = MongoPublishedReportStore.ReadContent(row, report);
                await published.WriteAsync(report, content, row.GetValue("esDemostracion", false) == true,
                    revision, cancellation);
                count++;
            }
        }
        return count;
    }
}
