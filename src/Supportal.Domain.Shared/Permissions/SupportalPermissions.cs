namespace Supportal.Permissions;

/// <summary>
/// Global (module-level) permissions. They are necessary but never sufficient for data access:
/// every operation also requires a grant on the specific database context (see DatabaseContextPermission).
/// </summary>
public static class SupportalPermissions
{
    public const string GroupName = "Supportal";

    public const string Dashboard = GroupName + ".Dashboard";

    public static class DatabaseContexts
    {
        public const string Default = GroupName + ".DatabaseContexts";
        public const string Manage = Default + ".Manage";
        public const string Select = Default + ".Select";
        public const string TestConnection = Default + ".TestConnection";
        public const string ManagePermissions = Default + ".ManagePermissions";
    }

    public const string DataExplorer = GroupName + ".DataExplorer";

    public static class Metadata
    {
        public const string Default = GroupName + ".Metadata";
        public const string Discover = Default + ".Discover";
        public const string Manage = Default + ".Manage";
    }

    public static class Queries
    {
        public const string Default = GroupName + ".Queries";
        public const string Execute = Default + ".Execute";
        public const string Export = Default + ".Export";
        public const string Manage = Default + ".Manage";
        public const string Approve = Default + ".Approve";
    }

    public static class Records
    {
        public const string Default = GroupName + ".Records";
        public const string View = Default + ".View";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
        public const string ViewSensitive = Default + ".ViewSensitive";
    }

    public static class DataCorrection
    {
        public const string Default = GroupName + ".DataCorrection";
        public const string Approve = Default + ".Approve";
    }

    public const string AuditLogs = GroupName + ".AuditLogs";

    public static class Configuration
    {
        public const string Default = GroupName + ".Configuration";
        public const string Safety = Default + ".Safety";
        public const string RiskPolicies = Default + ".RiskPolicies";
        public const string Providers = Default + ".Providers";
    }
}
