using Supportal.DatabaseContexts;
using Supportal.Permissions;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;

namespace Supportal.Data;

/// <summary>
/// Seeds provider switches and the three default roles. It never seeds database contexts or grants:
/// every target database is onboarded explicitly by an administrator.
/// </summary>
public class SupportalDataSeedContributor : IDataSeedContributor, ITransientDependency
{
    public const string AdminRole = "supportal-admin";
    public const string EngineerRole = "support-engineer";
    public const string ApproverRole = "support-approver";

    private readonly IRepository<DatabaseProviderConfiguration, Guid> _providerRepository;
    private readonly IIdentityRoleRepository _roleRepository;
    private readonly IdentityRoleManager _roleManager;
    private readonly IPermissionDataSeeder _permissionDataSeeder;
    private readonly IGuidGenerator _guidGenerator;

    public SupportalDataSeedContributor(
        IRepository<DatabaseProviderConfiguration, Guid> providerRepository,
        IIdentityRoleRepository roleRepository,
        IdentityRoleManager roleManager,
        IPermissionDataSeeder permissionDataSeeder,
        IGuidGenerator guidGenerator)
    {
        _providerRepository = providerRepository;
        _roleRepository = roleRepository;
        _roleManager = roleManager;
        _permissionDataSeeder = permissionDataSeeder;
        _guidGenerator = guidGenerator;
    }

    public async Task SeedAsync(DataSeedContext context)
    {
        await SeedProvidersAsync();
        await SeedRolesAsync();
    }

    private async Task SeedProvidersAsync()
    {
        foreach (var type in Enum.GetValues<DatabaseProviderType>())
        {
            if (await _providerRepository.AnyAsync(p => p.ProviderType == type))
            {
                continue;
            }

            // SQL Server is the only provider enabled and flagged security-tested out of the box.
            var enabled = type == DatabaseProviderType.SqlServer;
            await _providerRepository.InsertAsync(new DatabaseProviderConfiguration(_guidGenerator.Create(), type, enabled, enabled));
        }
    }

    private async Task SeedRolesAsync()
    {
        string[] engineer =
        {
            SupportalPermissions.Dashboard,
            SupportalPermissions.DatabaseContexts.Default,
            SupportalPermissions.DatabaseContexts.Select,
            SupportalPermissions.DataExplorer,
            SupportalPermissions.Queries.Default,
            SupportalPermissions.Queries.Execute,
            SupportalPermissions.Queries.Export,
            SupportalPermissions.Records.Default,
            SupportalPermissions.Records.View,
            SupportalPermissions.Records.Create,
            SupportalPermissions.Records.Update,
            SupportalPermissions.Records.Delete,
            SupportalPermissions.DataCorrection.Default
        };

        string[] approver = engineer.Concat(new[]
        {
            SupportalPermissions.DataCorrection.Approve,
            SupportalPermissions.Queries.Approve,
            SupportalPermissions.AuditLogs
        }).ToArray();

        string[] admin =
        {
            SupportalPermissions.Dashboard,
            SupportalPermissions.DatabaseContexts.Default,
            SupportalPermissions.DatabaseContexts.Select,
            SupportalPermissions.DatabaseContexts.Manage,
            SupportalPermissions.DatabaseContexts.TestConnection,
            SupportalPermissions.DatabaseContexts.ManagePermissions,
            SupportalPermissions.Metadata.Default,
            SupportalPermissions.Metadata.Discover,
            SupportalPermissions.Metadata.Manage,
            SupportalPermissions.Queries.Default,
            SupportalPermissions.Queries.Manage,
            SupportalPermissions.AuditLogs,
            SupportalPermissions.Configuration.Default,
            SupportalPermissions.Configuration.Safety,
            SupportalPermissions.Configuration.RiskPolicies,
            SupportalPermissions.Configuration.Providers
        };

        await EnsureRoleAsync(EngineerRole, engineer);
        await EnsureRoleAsync(ApproverRole, approver);
        await EnsureRoleAsync(AdminRole, admin);
    }

    private async Task EnsureRoleAsync(string name, string[] permissions)
    {
        if (await _roleRepository.FindByNormalizedNameAsync(name.ToUpperInvariant()) == null)
        {
            var role = new IdentityRole(_guidGenerator.Create(), name) { IsPublic = true };
            var result = await _roleManager.CreateAsync(role);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }

        await _permissionDataSeeder.SeedAsync(RolePermissionValueProvider.ProviderName, name, permissions);
    }
}
