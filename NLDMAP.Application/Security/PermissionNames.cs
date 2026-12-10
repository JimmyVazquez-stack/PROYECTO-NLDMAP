namespace NLDMAP.Application.Security;

public static class PermissionNames
{
    public const string ClaimType = "permission";
    public const string Access = "Administration.Access";
    public const string ReportsAnalyze = "Reports.Analyze";
    public const string ReportsMap = "Reports.Map";
    public const string ReportsReview = "Reports.Review";
    public const string ReportsRead = "Reports.Read";
    public const string ReportsCreate = "Reports.Create"; // Permiso público, fuera del catálogo administrativo.
    public const string UsersRead = "Users.Read";
    public const string UsersEdit = "Users.Edit";
    public const string UsersStatus = "Users.Status";
    public const string RolesRead = "Roles.Read";
    public const string RolesManage = "Roles.Manage";
    public const string RolesAssign = "Roles.Assign";
    public const string AuditRead = "Audit.Read";
    public const string InvitationsManage = "Invitations.Manage";
    public const string CatalogsRead = "Catalogs.Read";
    public const string CatalogsManage = "Catalogs.Manage";

    public static readonly IReadOnlyDictionary<string, string> Catalog =
        new Dictionary<string, string>
        {
            [ReportsAnalyze] = "Consultar reportes para análisis",
            [ReportsMap] = "Consultar mapa administrativo",
            [ReportsReview] = "Revisar, validar y publicar reportes",
            [ReportsRead] = "Consultar reportes",
            [UsersRead] = "Consultar usuarios", [UsersEdit] = "Editar perfiles",
            [UsersStatus] = "Activar y desactivar cuentas", [RolesRead] = "Consultar roles",
            [RolesManage] = "Administrar roles y permisos", [RolesAssign] = "Asignar roles",
            [AuditRead] = "Consultar auditoría", [InvitationsManage] = "Administrar invitaciones",
            [CatalogsRead] = "Consultar catalogos",[CatalogsManage] = "Administrar catalogos",
        };
}