using Supportal.Localization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;

namespace Supportal.Permissions;

public class SupportalPermissionDefinitionProvider : PermissionDefinitionProvider
{
    public override void Define(IPermissionDefinitionContext context)
    {
        var group = context.AddGroup(SupportalPermissions.GroupName, L("Permission:Supportal"));

        group.AddPermission(SupportalPermissions.Dashboard, L("Permission:Dashboard"));

        var contexts = group.AddPermission(SupportalPermissions.DatabaseContexts.Default, L("Permission:DatabaseContexts"));
        contexts.AddChild(SupportalPermissions.DatabaseContexts.Select, L("Permission:DatabaseContexts.Select"));
        contexts.AddChild(SupportalPermissions.DatabaseContexts.Manage, L("Permission:DatabaseContexts.Manage"));
        contexts.AddChild(SupportalPermissions.DatabaseContexts.TestConnection, L("Permission:DatabaseContexts.TestConnection"));
        contexts.AddChild(SupportalPermissions.DatabaseContexts.ManagePermissions, L("Permission:DatabaseContexts.ManagePermissions"));

        group.AddPermission(SupportalPermissions.DataExplorer, L("Permission:DataExplorer"));

        var metadata = group.AddPermission(SupportalPermissions.Metadata.Default, L("Permission:Metadata"));
        metadata.AddChild(SupportalPermissions.Metadata.Discover, L("Permission:Metadata.Discover"));
        metadata.AddChild(SupportalPermissions.Metadata.Manage, L("Permission:Metadata.Manage"));

        var queries = group.AddPermission(SupportalPermissions.Queries.Default, L("Permission:Queries"));
        queries.AddChild(SupportalPermissions.Queries.Execute, L("Permission:Queries.Execute"));
        queries.AddChild(SupportalPermissions.Queries.Export, L("Permission:Queries.Export"));
        queries.AddChild(SupportalPermissions.Queries.Manage, L("Permission:Queries.Manage"));
        queries.AddChild(SupportalPermissions.Queries.Approve, L("Permission:Queries.Approve"));

        var records = group.AddPermission(SupportalPermissions.Records.Default, L("Permission:Records"));
        records.AddChild(SupportalPermissions.Records.View, L("Permission:Records.View"));
        records.AddChild(SupportalPermissions.Records.Create, L("Permission:Records.Create"));
        records.AddChild(SupportalPermissions.Records.Update, L("Permission:Records.Update"));
        records.AddChild(SupportalPermissions.Records.Delete, L("Permission:Records.Delete"));
        records.AddChild(SupportalPermissions.Records.ViewSensitive, L("Permission:Records.ViewSensitive"));

        var corrections = group.AddPermission(SupportalPermissions.DataCorrection.Default, L("Permission:DataCorrection"));
        corrections.AddChild(SupportalPermissions.DataCorrection.Approve, L("Permission:DataCorrection.Approve"));

        group.AddPermission(SupportalPermissions.AuditLogs, L("Permission:AuditLogs"));

        var configuration = group.AddPermission(SupportalPermissions.Configuration.Default, L("Permission:Configuration"));
        configuration.AddChild(SupportalPermissions.Configuration.Safety, L("Permission:Configuration.Safety"));
        configuration.AddChild(SupportalPermissions.Configuration.RiskPolicies, L("Permission:Configuration.RiskPolicies"));
        configuration.AddChild(SupportalPermissions.Configuration.Providers, L("Permission:Configuration.Providers"));
    }

    private static LocalizableString L(string name) => LocalizableString.Create<SupportalResource>(name);
}
