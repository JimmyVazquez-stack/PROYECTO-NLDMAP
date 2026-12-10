using MongoDB.Bson;
using MongoDB.Driver;
using NLDMAP.Domain.Reports;

namespace NLDMAP.Infrastructure.Reports;

public sealed class DemoReportSeeder(IMongoDatabase database, PublishedReportBackfill backfill)
{
    public async Task<int> SeedAsync(CancellationToken cancellationToken)
    {
        var reports = database.GetCollection<BsonDocument>("reportes");
        var writes = Enumerable.Range(0, 100).Select(index =>
        {
            var document = CreateDocument(index);
            return new UpdateOneModel<BsonDocument>(
                Builders<BsonDocument>.Filter.Eq("_id", document["_id"]),
                new BsonDocument("$setOnInsert", document)) { IsUpsert = true };
        });

        var result = await reports.BulkWriteAsync(writes, new BulkWriteOptions { IsOrdered = false }, cancellationToken);
        await backfill.RunAsync(demoOnly: true, cancellationToken);
        return result.Upserts.Count;
    }

    private static BsonDocument CreateDocument(int index)
    {
        var place = Places[index % Places.Length];
        var caseInArea = index / Places.Length;
        var number = index + 1;
        var female = index % 2 == 0;
        var age = 15 + index * 7 % 61;
        var eventDate = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(index % 50 * 3);
        var hour = $"{(7 + index % 13):00}:{(index % 4 * 15):00}";
        var name = female ? FemaleNames[index / 2 % FemaleNames.Length] : MaleNames[index / 2 % MaleNames.Length];
        var description = Descriptions[index % Descriptions.Length];
        var folio = $"DEMO-MX-{number:000}";
        var (latitudeOffset, longitudeOffset) = caseInArea switch
        {
            0 => (0d, 0d),
            1 => (.021, .027),
            2 => (-.014, -.022),
            _ => (.012, -.026)
        };
        var coordinates = new CoordenadasReporte(place.Latitude + latitudeOffset, place.Longitude + longitudeOffset);

        var report = new Reporte(folio, "nldmap-demo", eventDate.AddDays(1), "Aprobado",
            new PersonaReportada(name, "Ejemplo", $"Caso {number:00}", eventDate.AddYears(-age), null,
                female ? "Femenino" : "Masculino", null, "Mexicana", age < 18 ? "Estudiante" : "Actividad simulada",
                "Media", null, description)
            {
                EstaturaCm = 147 + index * 7 % 41,
                Complexion = index % 3 == 0 ? "Delgada" : "Media"
            },
            new HechosReporte(eventDate, hour, eventDate, "Caso ficticio",
                $"Simulación de un último avistamiento en una zona pública de {place.Municipality}, {place.State}, a las {hour}."),
            new UbicacionReporte(null, place.State, place.Municipality, "Zona urbana",
                null, "Punto aproximado para demostración del mapa.", coordinates),
            new DatosAdicionalesReporte(null, null, null, null, null, null),
            AutorizaPublicacion: true, MantenerAnonimato: true);

        var document = ReportDocument.Write(report);
        document["esDemostracion"] = true;
        document["estadoRevision"] = new BsonDocument { ["codigo"] = "aprobado", ["nombre"] = "Aprobado" };
        document["estadoPublicacion"] = "publicado";
        return document;
    }

    private static readonly string[] FemaleNames = ["Ana", "Elena", "Isabel", "Mariana", "Lucía", "Sofía", "Valeria"];
    private static readonly string[] MaleNames = ["Emilio", "Diego", "Mateo", "Gabriel", "Luis", "Hugo", "Daniel"];
    private static readonly string[] Descriptions =
    [
        "Cabello oscuro y ondulado, lunar en la mejilla izquierda. Llevaba chamarra gris y tenis blancos.",
        "Cabello corto y castaño, lentes de armazón negro. Llevaba sudadera azul y mochila de tela.",
        "Cabello rizado hasta los hombros, pecas visibles. Llevaba chamarra verde y pantalón oscuro.",
        "Bigote corto y cicatriz sobre la ceja derecha. Llevaba camisa clara y tenis grises.",
        "Cabello lacio, usa lentes redondos. Llevaba abrigo beige y botas cafés.",
        "Cabello oscuro y corto, lunar visible en el cuello. Llevaba gorra gris y pantalón de mezclilla."
    ];

    private static readonly (string State, string Municipality, double Latitude, double Longitude)[] Places =
    [
        ("Aguascalientes", "Aguascalientes", 21.88, -102.29),
        ("Baja California", "Mexicali", 32.63, -115.45),
        ("Baja California Sur", "La Paz", 24.14, -110.31),
        ("Campeche", "Campeche", 19.84, -90.53),
        ("Chiapas", "Tuxtla Gutiérrez", 16.75, -93.12),
        ("Chihuahua", "Chihuahua", 28.64, -106.07),
        ("Ciudad de México", "Cuauhtémoc", 19.43, -99.15),
        ("Coahuila", "Saltillo", 25.43, -101.00),
        ("Colima", "Colima", 19.24, -103.73),
        ("Durango", "Durango", 24.03, -104.66),
        ("Estado de México", "Toluca", 19.29, -99.66),
        ("Guanajuato", "Guanajuato", 21.02, -101.26),
        ("Guerrero", "Chilpancingo de los Bravo", 17.55, -99.50),
        ("Hidalgo", "Pachuca de Soto", 20.10, -98.76),
        ("Jalisco", "Guadalajara", 20.67, -103.35),
        ("Michoacán", "Morelia", 19.70, -101.19),
        ("Morelos", "Cuernavaca", 18.92, -99.23),
        ("Nayarit", "Tepic", 21.50, -104.89),
        ("Nuevo León", "Monterrey", 25.68, -100.31),
        ("Oaxaca", "Oaxaca de Juárez", 17.07, -96.73),
        ("Puebla", "Puebla", 19.04, -98.20),
        ("Querétaro", "Querétaro", 20.59, -100.39),
        ("Quintana Roo", "Othón P. Blanco", 18.50, -88.30),
        ("San Luis Potosí", "San Luis Potosí", 22.15, -100.98),
        ("Sinaloa", "Culiacán", 24.80, -107.39),
        ("Sonora", "Hermosillo", 29.08, -110.96),
        ("Tabasco", "Centro", 18.00, -92.94),
        ("Tamaulipas", "Victoria", 23.73, -99.14),
        ("Tlaxcala", "Tlaxcala", 19.32, -98.24),
        ("Veracruz", "Xalapa", 19.54, -96.93),
        ("Yucatán", "Mérida", 20.97, -89.62),
        ("Zacatecas", "Zacatecas", 22.77, -102.58)
    ];
}
