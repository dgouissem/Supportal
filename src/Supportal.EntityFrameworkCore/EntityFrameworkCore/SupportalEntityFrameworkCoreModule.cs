using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.Queries;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.BackgroundJobs.EntityFrameworkCore;
using Volo.Abp.Domain.Entities;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.SqlServer;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;

namespace Supportal.EntityFrameworkCore;

[DependsOn(
    typeof(SupportalDomainModule),
    typeof(AbpIdentityEntityFrameworkCoreModule),
    typeof(AbpOpenIddictEntityFrameworkCoreModule),
    typeof(AbpPermissionManagementEntityFrameworkCoreModule),
    typeof(AbpSettingManagementEntityFrameworkCoreModule),
    typeof(AbpEntityFrameworkCoreSqlServerModule),
    typeof(AbpBackgroundJobsEntityFrameworkCoreModule),
    typeof(AbpAuditLoggingEntityFrameworkCoreModule),
    typeof(AbpFeatureManagementEntityFrameworkCoreModule)
)]
public class SupportalEntityFrameworkCoreModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        SupportalEfCoreEntityExtensionMappings.Configure();
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddAbpDbContext<SupportalDbContext>(options =>
        {
            options.AddDefaultRepositories(includeAllEntities: true);
            options.Entity<DatabaseContext>(o => o.DefaultWithDetailsFunc = q => q.Include(x => x.SecretReferences));
            options.Entity<AuthorizedTable>(o => o.DefaultWithDetailsFunc = q => q.Include(x => x.Columns).Include(x => x.OperationPermissions));
            options.Entity<PredefinedQuery>(o => o.DefaultWithDetailsFunc = q => q.Include(x => x.Versions).ThenInclude(v => v.Parameters));
            options.Entity<DataCorrectionRequest>(o => o.DefaultWithDetailsFunc = q => q.Include(x => x.Details).Include(x => x.Approvals));
        });

        Configure<AbpDbContextOptions>(options =>
        {
            // Supportal's own database only. Target databases never go through EF Core's shared DbContext.
            options.UseSqlServer();
        });
    }
}
