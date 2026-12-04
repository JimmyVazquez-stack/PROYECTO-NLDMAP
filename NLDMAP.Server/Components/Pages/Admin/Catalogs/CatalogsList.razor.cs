namespace NLDMAP.Server.Components.Pages.Admin.Catalogs;

public partial class CatalogsList
{
    private static readonly CatalogEntry[] Catalogos =
    [
        new("Tez", "/Admin/Catalogs/Tez", "Tonos de piel de la escala Monk."),
        new("Regiones corporales", "/Admin/Catalogs/CorporalRegions",
            "Zonas del cuerpo para registrar señas particulares."),
        new("Tipos de seña", "/Admin/Catalogs/TypeSign", "Cicatrices, tatuajes y otras señas particulares."),
        new("Códigos postales (SEPOMEX)", "/Admin/Catalogs/SepomexCatalog",
            "Consulta y carga oficial de códigos postales, municipios y asentamientos."),
        .. CatalogoViews.Todos.Select(catalogo => new CatalogEntry(
            catalogo.Nombre, $"/Admin/Catalogs/{catalogo.Ruta}", catalogo.Descripcion))
    ];

    private sealed record CatalogEntry(string Nombre, string Ruta, string? Descripcion = null);
}
