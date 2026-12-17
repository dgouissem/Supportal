using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Supportal.TargetDatabases.Health;
using Supportal.TargetDatabases.Providers.Sqlite;
using Volo.Abp;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Modularity;

namespace Supportal.TargetDatabases;

/// <summary>
/// Multi-database infrastructure: provider adapters, secret stores, per-operation connection factory,
/// query executor, generic record manager, metadata discovery and health monitoring.
/// </summary>
[DependsOn(
    typeof(SupportalDomainModule),
    typeof(AbpBackgroundWorkersModule)
)]
public class SupportalTargetDatabasesModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();
        Configure<SupportalTargetDatabaseOptions>(configuration.GetSection("Supportal:TargetDatabases"));

        var enableSqlite = configuration.GetValue<bool>("Supportal:TargetDatabases:EnableSqliteProvider");
        context.Services.AddSingleton<SqliteDatabaseProvider>();
        if (enableSqlite)
        {
            context.Services.AddSingleton<IDatabaseProvider>(sp => sp.GetRequiredService<SqliteDatabaseProvider>());
        }
    }

    public override async Task OnApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        var options = context.ServiceProvider.GetRequiredService<IOptions<SupportalTargetDatabaseOptions>>().Value;
        if (options.HealthCheckInterval > TimeSpan.Zero)
        {
            await context.AddBackgroundWorkerAsync<DatabaseContextHealthWorker>();
        }
    }
}
