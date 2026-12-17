using Supportal.EntityFrameworkCore;
using Volo.Abp.Autofac;
using Volo.Abp.Modularity;

namespace Supportal.DbMigrator;

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(SupportalEntityFrameworkCoreModule),
    typeof(SupportalApplicationContractsModule)
)]
public class SupportalDbMigratorModule : AbpModule
{
}
