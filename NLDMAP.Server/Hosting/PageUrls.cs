using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Routing.Patterns;

namespace NLDMAP.Server.Hosting;

internal static class PageUrls
{
    private static readonly Dictionary<string, string> LegacyPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        ["/mapa"] = "/Map",
        ["/quienes-somos"] = "/About",
        ["/reportes/crear"] = "/Reports/Create",
        ["/reportes/mis-reportes"] = "/Reports/MyReports",
        ["/Reports/My-reports"] = "/Reports/MyReports",
        ["/CreateContribution"] = "/Reports/Sightings/New",
        ["/Admin/Mapa"] = "/Admin/Analysis/Map",
        ["/Admin/Administration"] = "/Admin",
        ["/admin/analisis/mapa"] = "/Admin/Analysis/Map",
        ["/admin/analisis/reportes"] = "/Admin/Analysis/Reports",
        ["/admin/reportes/crear"] = "/Admin/Reports/Create",
        ["/admin/reportes"] = "/Admin/Reports",
        ["/reports/review"] = "/Admin/Reports/Review",
        ["/report-manager/reports/review"] = "/Admin/Reports/Review",
        ["/not-found"] = "/NotFound",
        ["/admin/not-found"] = "/Admin/NotFound",
        ["/Account/Admin/SignIn"] = "/Account/Login",
        ["/Account/Public/SignIn"] = "/Account/Login",
        ["/Account/Public/SingIn"] = "/Account/Login",
        ["/Account/Public/ForgotPassword"] = "/Account/ForgotPassword",
        ["/Account/Public/ResetPassword"] = "/Account/ResetPassword",
        ["/cuenta/restablecer"] = "/Account/ResetPassword",
        ["/Admin/Catalogs/Tez"] = "/Admin/Catalogs/SkinTones",
        ["/Admin/Catalogs/TypeSign"] = "/Admin/Catalogs/DistinctiveMarkTypes",
        ["/Admin/Catalogs/CorporalRegions"] = "/Admin/Catalogs/BodyRegions",
        ["/Admin/Catalogs/SepomexCatalog"] = "/Admin/Catalogs/PostalCodes",
        ["/Admin/Catalogs/generos"] = "/Admin/Catalogs/Genders",
        ["/Admin/Catalogs/orientaciones-sexuales"] = "/Admin/Catalogs/SexualOrientations",
        ["/Admin/Catalogs/circunstancias"] = "/Admin/Catalogs/Circumstances",
        ["/Admin/Catalogs/nacionalidades"] = "/Admin/Catalogs/Nationalities",
        ["/Admin/Catalogs/parentescos"] = "/Admin/Catalogs/Relationships",
        ["/Admin/Catalogs/complexiones"] = "/Admin/Catalogs/BodyBuilds",
        ["/Admin/Catalogs/discapacidades"] = "/Admin/Catalogs/Disabilities",
        ["/Admin/Catalogs/ocupaciones"] = "/Admin/Catalogs/Occupations",
        ["/Admin/Catalogs/vehiculos"] = "/Admin/Catalogs/Vehicles",
        ["/Admin/Catalogs/tipos-cabello"] = "/Admin/Catalogs/HairTypes",
        ["/Admin/Catalogs/colores"] = "/Admin/Catalogs/Colors",
        ["/Admin/Catalogs/tipos-calzado"] = "/Admin/Catalogs/FootwearTypes",
        ["/Admin/Catalogs/tipos-vestimenta"] = "/Admin/Catalogs/ClothingTypes",
    };

    private static readonly Dictionary<string, string> RenamedPaths = LegacyPaths.Values
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToDictionary(path => path, path => path, StringComparer.OrdinalIgnoreCase);

    internal static string NormalizeAlias(string path)
    {
        var trimmed = path.Length > 1 ? path.TrimEnd('/') : path;
        return LegacyPaths.TryGetValue(trimmed, out var canonical) || RenamedPaths.TryGetValue(trimmed, out canonical)
            ? canonical : path;
    }

    internal static IApplicationBuilder UseNldmapPageUrls(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            if ((!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)) || request.Path.Value is not { } path)
            {
                await next(context);
                return;
            }

            var canonical = NormalizeAlias(path);
            if (canonical == path && context.GetEndpoint() is RouteEndpoint endpoint &&
                endpoint.Metadata.GetMetadata<ComponentTypeMetadata>() is not null)
                canonical = ApplyRouteCasing(path, endpoint.RoutePattern);

            if (!string.Equals(canonical, path, StringComparison.Ordinal))
            {
                var location = request.PathBase.Add(new PathString(canonical)).ToUriComponent() + request.QueryString;
                context.Response.Redirect(location, permanent: true, preserveMethod: true);
                return;
            }

            await next(context);
        });

    private static string ApplyRouteCasing(string path, RoutePattern route)
    {
        var segments = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length != route.PathSegments.Count)
            return path;

        for (var i = 0; i < segments.Length; i++)
        {
            if (route.PathSegments[i].Parts is [RoutePatternLiteralPart literal])
                segments[i] = literal.Content;
        }

        return "/" + string.Join("/", segments);
    }
}
