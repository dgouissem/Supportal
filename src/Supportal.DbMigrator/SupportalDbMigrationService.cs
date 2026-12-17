using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Supportal.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;

namespace Supportal.DbMigrator;

/// <summary>Applies EF Core migrations to Supportal's OWN database and seeds it. Never touches target databases.</summary>
public class SupportalDbMigrationService : ITransientDependency
{
    private readonly IDataSeeder _dataSeeder;
    private readonly IDbContextProvider<SupportalDbContext> _dbContextProvider;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public ILogger<SupportalDbMigrationService> Logger { get; set; } = NullLogger<SupportalDbMigrationService>.Instance;

    public SupportalDbMigrationService(IDataSeeder dataSeeder, IDbContextProvider<SupportalDbContext> dbContextProvider, IUnitOfWorkManager unitOfWorkManager)
    {
        _dataSeeder = dataSeeder;
        _dbContextProvider = dbContextProvider;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task MigrateAsync()
    {
        Logger.LogInformation("Migrating Supportal database schema...");
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
        {
            var dbContext = await _dbContextProvider.GetDbContextAsync();
            await dbContext.Database.MigrateAsync();
            await uow.CompleteAsync();
        }

        Logger.LogInformation("Seeding initial data...");
        await _dataSeeder.SeedAsync(new DataSeedContext()
            .WithProperty(IdentityDataSeedContributorProperties.AdminEmail, "admin@supportal.local")
            .WithProperty(IdentityDataSeedContributorProperties.AdminPassword, "1q2w3E*"));
        Logger.LogInformation("Done. Change the admin password and connect the organization identity provider before go-live.");
    }
}

internal static class IdentityDataSeedContributorProperties
{
    public const string AdminEmail = "AdminEmail";
    public const string AdminPassword = "AdminPassword";
}
