using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Supportal.EntityFrameworkCore;
using Supportal.TargetDatabases;
using Supportal.TargetDatabases.Secrets;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.FeatureManagement;
using Volo.Abp.PermissionManagement;
using Volo.Abp.SettingManagement;
using Volo.Abp.Modularity;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace Supportal.Infrastructure;

[DependsOn(
    typeof(SupportalApplicationModule),
    typeof(SupportalEntityFrameworkCoreModule),
    typeof(SupportalTargetDatabasesModule),
    typeof(AbpTestBaseModule),
    typeof(AbpAutofacModule),
    typeof(AbpEntityFrameworkCoreSqliteModule)
)]
public class SupportalTestModule : AbpModule
{
    private SqliteConnection? _connection;

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpBackgroundJobOptions>(o => o.IsJobExecutionEnabled = false);
        Configure<AbpBackgroundWorkerOptions>(o => o.IsEnabled = false);

        // ABP saves static permission, setting and feature definitions from a background task at start-up.
        // In tests that task races the seeder on the single in-memory SQLite connection, so turn it off.
        Configure<PermissionManagementOptions>(o =>
        {
            o.SaveStaticPermissionsToDatabase = false;
            o.IsDynamicPermissionStoreEnabled = false;
        });
        Configure<SettingManagementOptions>(o =>
        {
            o.SaveStaticSettingsToDatabase = false;
            o.IsDynamicSettingStoreEnabled = false;
        });
        Configure<FeatureManagementOptions>(o =>
        {
            o.SaveStaticFeaturesToDatabase = false;
            o.IsDynamicFeatureStoreEnabled = false;
        });
        Configure<SupportalTargetDatabaseOptions>(o =>
        {
            o.HealthCheckInterval = TimeSpan.Zero;
            o.SecretCacheDuration = TimeSpan.FromMinutes(5);
        });

        // Target databases in tests are SQLite files. The test adapter reports itself production-ready so
        // production workflows (approval, confirmation) can be exercised without a SQL Server instance.
        context.Services.AddSingleton<Supportal.TargetDatabases.IDatabaseProvider, TestSqliteProvider>();
        context.Services.AddSingleton<TestSecretStore>();
        context.Services.AddSingleton<IDatabaseSecretStore>(sp => sp.GetRequiredService<TestSecretStore>());

        context.Services.AddAlwaysDisableUnitOfWorkTransaction();

        _connection = CreateDatabaseAndGetConnection();
        Configure<AbpDbContextOptions>(options =>
        {
            options.Configure(c => c.DbContextOptions.UseSqlite(_connection));
        });
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        AsyncHelper.RunSync(async () =>
        {
            using var scope = context.ServiceProvider.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IDataSeeder>().SeedAsync();
        });
    }

    public override void OnApplicationShutdown(ApplicationShutdownContext context)
    {
        _connection?.Dispose();
    }

    private static SqliteConnection CreateDatabaseAndGetConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<SupportalDbContext>().UseSqlite(connection).Options;
        using var dbContext = new SupportalDbContext(options);
        dbContext.GetService<IRelationalDatabaseCreator>().CreateTables();
        return connection;
    }
}
