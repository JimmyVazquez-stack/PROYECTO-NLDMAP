namespace NLDMAP.Server.Components.Shared.Reports;

internal static class MexicanStates
{
    internal sealed record State(string Name, double South, double West, double North, double East);

    // Bounding boxes derived from Natural Earth v5.1.2, 1:10m Admin 1 (public domain).
    internal static readonly IReadOnlyList<State> All =
    [
        new("Aguascalientes", 21.670, -102.856, 22.465, -101.845),
        new("Baja California", 27.999, -118.369, 32.713, -112.541),
        new("Baja California Sur", 22.872, -115.754, 28.001, -109.414),
        new("Campeche", 17.802, -92.486, 20.824, -89.014),
        new("Chiapas", 14.546, -94.125, 17.994, -90.380),
        new("Chihuahua", 25.620, -109.154, 31.778, -103.310),
        new("Ciudad de México", 19.058, -99.335, 19.571, -98.939),
        new("Coahuila", 24.565, -103.963, 29.894, -99.807),
        new("Colima", 18.325, -114.799, 19.537, -103.478),
        new("Durango", 22.319, -107.126, 26.839, -102.490),
        new("Estado de México", 18.389, -100.624, 20.309, -98.596),
        new("Guanajuato", 19.905, -102.100, 21.873, -99.707),
        new("Guerrero", 16.318, -102.180, 18.871, -98.002),
        new("Hidalgo", 19.586, -99.844, 21.399, -98.000),
        new("Jalisco", 18.954, -105.699, 22.772, -101.521),
        new("Michoacán", 17.916, -103.742, 20.403, -100.123),
        new("Morelos", 18.350, -99.511, 19.142, -98.646),
        new("Nayarit", 20.685, -106.689, 23.037, -103.945),
        new("Nuevo León", 23.190, -101.216, 27.794, -98.446),
        new("Oaxaca", 15.658, -98.555, 18.669, -93.865),
        new("Puebla", 17.892, -99.050, 20.825, -96.728),
        new("Querétaro", 19.938, -100.569, 21.646, -99.042),
        new("Quintana Roo", 17.888, -89.415, 21.623, -86.701),
        new("San Luis Potosí", 21.174, -102.300, 24.565, -98.348),
        new("Sinaloa", 22.449, -109.441, 27.077, -105.389),
        new("Sonora", 26.237, -115.040, 32.499, -108.466),
        new("Tabasco", 17.252, -94.137, 18.648, -90.991),
        new("Tamaulipas", 22.220, -100.126, 27.670, -97.139),
        new("Tlaxcala", 19.106, -98.709, 19.731, -97.613),
        new("Veracruz", 17.150, -98.642, 22.481, -93.590),
        new("Yucatán", 19.651, -90.442, 21.616, -87.525),
        new("Zacatecas", 21.042, -104.330, 25.166, -100.828),
    ];

    internal static string? Normalize(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        "DISTRITO FEDERAL" or "CDMX" or "MÉXICO D.F." => "Ciudad de México",
        "MÉXICO" or "MEXICO" or "EDOMEX" => "Estado de México",
        "COAHUILA DE ZARAGOZA" => "Coahuila",
        "VERACRUZ DE IGNACIO DE LA LLAVE" or "ESTADO DE VERACRUZ" => "Veracruz",
        "MICHOACÁN DE OCAMPO" => "Michoacán",
        "QUERÉTARO DE ARTEAGA" => "Querétaro",
        _ => value?.Trim()
    };
}
