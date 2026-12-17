using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Supportal.EntityFrameworkCore;

/// <summary>Used by the EF Core CLI (dotnet ef migrations ...) for Supportal's own database only.</summary>
public class SupportalDbContextFactory : IDesignTimeDbContextFactory<SupportalDbContext>
{
    public SupportalDbContext CreateDbContext(string[] args)
    {
        SupportalEfCoreEntityExtensionMappings.Configure();
        var configuration = BuildConfiguration();
        var connectionString = configuration.GetConnectionString(SupportalConsts.ConnectionStringName)
                               ?? "Server=(LocalDb)\\MSSQLLocalDB;Database=Supportal;Trusted_Connection=True;TrustServerCertificate=True";

        var builder = new DbContextOptionsBuilder<SupportalDbContext>().UseSqlServer(connectionString);
        return new SupportalDbContext(builder.Options);
    }

    private static IConfigurationRoot BuildConfiguration()
    {
        var basePath = Path.Combine(Directory.GetCurrentDirectory(), "../Supportal.DbMigrator/");
        var builder = new ConfigurationBuilder()
            .SetBasePath(Directory.Exists(basePath) ? basePath : Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables();
        return builder.Build();
    }
}
