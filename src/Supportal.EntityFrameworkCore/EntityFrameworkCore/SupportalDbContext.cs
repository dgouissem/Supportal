using Microsoft.EntityFrameworkCore;
using Supportal.Auditing;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.Queries;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.BackgroundJobs.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;

namespace Supportal.EntityFrameworkCore;

/// <summary>
/// Supportal's OWN database (configuration, permissions, queries, corrections, audit).
/// Target databases are never mapped here: they are reached through IDatabaseConnectionFactory.
/// </summary>
[ReplaceDbContext(typeof(IIdentityDbContext))]
[ConnectionStringName(SupportalConsts.ConnectionStringName)]
public class SupportalDbContext : AbpDbContext<SupportalDbContext>, IIdentityDbContext
{
    public DbSet<DatabaseContext> DatabaseContexts { get; set; } = default!;
    public DbSet<DatabaseConnectionSecretReference> DatabaseConnectionSecretReferences { get; set; } = default!;
    public DbSet<DatabaseProviderConfiguration> DatabaseProviderConfigurations { get; set; } = default!;
    public DbSet<DatabaseContextConfigurationHistory> DatabaseContextConfigurationHistories { get; set; } = default!;
    public DbSet<DatabaseContextPermission> DatabaseContextPermissions { get; set; } = default!;

    public DbSet<AuthorizedSchema> AuthorizedSchemas { get; set; } = default!;
    public DbSet<AuthorizedTable> AuthorizedTables { get; set; } = default!;
    public DbSet<AuthorizedColumn> AuthorizedColumns { get; set; } = default!;
    public DbSet<TableOperationPermission> TableOperationPermissions { get; set; } = default!;

    public DbSet<PredefinedQuery> PredefinedQueries { get; set; } = default!;
    public DbSet<QueryVersion> QueryVersions { get; set; } = default!;
    public DbSet<QueryParameter> QueryParameters { get; set; } = default!;
    public DbSet<QueryExecutionLog> QueryExecutionLogs { get; set; } = default!;

    public DbSet<DataCorrectionRequest> DataCorrectionRequests { get; set; } = default!;
    public DbSet<DataCorrectionDetail> DataCorrectionDetails { get; set; } = default!;
    public DbSet<DataCorrectionApproval> DataCorrectionApprovals { get; set; } = default!;
    public DbSet<OperationRiskPolicy> OperationRiskPolicies { get; set; } = default!;
    public DbSet<SupportIncidentReference> SupportIncidentReferences { get; set; } = default!;

    public DbSet<DataModificationAuditLog> DataModificationAuditLogs { get; set; } = default!;
    public DbSet<DatabaseAccessAuditLog> DatabaseAccessAuditLogs { get; set; } = default!;

    // IIdentityDbContext
    public DbSet<IdentityUser> Users { get; set; } = default!;
    public DbSet<IdentityRole> Roles { get; set; } = default!;
    public DbSet<IdentityClaimType> ClaimTypes { get; set; } = default!;
    public DbSet<OrganizationUnit> OrganizationUnits { get; set; } = default!;
    public DbSet<IdentitySecurityLog> SecurityLogs { get; set; } = default!;
    public DbSet<IdentityLinkUser> LinkUsers { get; set; } = default!;
    public DbSet<IdentityUserDelegation> UserDelegations { get; set; } = default!;
    public DbSet<IdentitySession> Sessions { get; set; } = default!;
    public DbSet<IdentityUserPasswordHistory> UserPasswordHistories { get; set; } = default!;

    public SupportalDbContext(DbContextOptions<SupportalDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ConfigurePermissionManagement();
        builder.ConfigureSettingManagement();
        builder.ConfigureBackgroundJobs();
        builder.ConfigureAuditLogging();
        builder.ConfigureIdentity();
        builder.ConfigureOpenIddict();
        builder.ConfigureFeatureManagement();

        builder.ConfigureSupportal();
    }
}
