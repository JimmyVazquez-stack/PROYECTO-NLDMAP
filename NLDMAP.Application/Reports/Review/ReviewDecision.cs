using NLDMAP.Domain.Reports;

namespace NLDMAP.Application.Reports;

public sealed record ReviewDecision(Reporte Report, string Version, bool CanAct, bool Pending, bool Validated,
    bool Published, PublicationContent Publication, bool PublicationPending = false)
{
    public IReadOnlyList<(string Section, string Label, string? Value)> Fields =>
    [
        ("Persona", "Nombres", Report.Persona.Nombres), ("Persona", "Primer apellido", Report.Persona.PrimerApellido),
        ("Persona", "Segundo apellido", Report.Persona.SegundoApellido), ("Persona", "Fecha de nacimiento", Report.Persona.FechaNacimiento?.ToString("dd/MM/yyyy")),
        ("Persona", "Apodos", Report.Persona.Apodos), ("Persona", "Sexo", Report.Persona.Sexo),
        ("Persona", "Orientación sexual", Report.Persona.OrientacionSexual), ("Persona", "CURP", Report.Persona.Curp),
        ("Persona", "Ocupación", Report.Persona.Ocupacion), ("Persona", "Nacionalidad", Report.Persona.Nacionalidad),
        ("Persona", "Rasgos físicos", Report.Persona.RasgosFisicos), ("Persona", "Tez", Report.Persona.NombreTez),
        ("Persona", "Complexión", Report.Persona.Complexion), ("Persona", "Estatura (cm)", Report.Persona.EstaturaCm?.ToString()),
        ("Hechos", "Descripción", Report.Hechos.Descripcion), ("Hechos", "Fecha", Report.Hechos.Fecha?.ToString("dd/MM/yyyy")),
        ("Hechos", "Hora", Report.Hechos.Hora), ("Hechos", "Fecha de detección", Report.Hechos.FechaDeteccion?.ToString("dd/MM/yyyy")),
        ("Hechos", "Circunstancia", Report.Hechos.Circunstancia),
        ("Ubicación", "Estado", Report.Ubicacion.Estado), ("Ubicación", "Municipio", Report.Ubicacion.Municipio),
        ("Ubicación", "Asentamiento", Report.Ubicacion.Asentamiento), ("Ubicación", "Código postal", Report.Ubicacion.CodigoPostal),
        ("Ubicación", "Calle", Report.Ubicacion.Calle), ("Ubicación", "Referencias", Report.Ubicacion.Referencias),
        ("Ubicación", "Coordenadas", Report.Ubicacion.Coordenadas?.ToString()),
        ("Otros datos", "Marca del vehículo", Report.DatosAdicionales.MarcaVehiculo), ("Otros datos", "Modelo", Report.DatosAdicionales.ModeloVehiculo),
        ("Otros datos", "Año", Report.DatosAdicionales.AnoVehiculo?.ToString()), ("Otros datos", "Placa", Report.DatosAdicionales.PlacaVehiculo),
        ("Otros datos", "Color", Report.DatosAdicionales.ColorVehiculo), ("Otros datos", "Persona relacionada", Report.DatosAdicionales.NombrePersonaRelacionada),
        ("Otros datos", "Descripción de participación", Report.DatosAdicionales.DescripcionPersonaRelacionada),
        ("Otros datos", "Parentesco de persona relacionada", Report.DatosAdicionales.ParentescoPersonaRelacionada),
        ("Reportante", "Nombre del reportante", Report.Reportante?.NombreCompleto), ("Reportante", "Correo", Report.Reportante?.Correo),
        ("Reportante", "Teléfono", Report.Reportante?.Telefono), ("Reportante", "Parentesco", Report.DatosAdicionales.ParentescoReportante)
    ];
}
