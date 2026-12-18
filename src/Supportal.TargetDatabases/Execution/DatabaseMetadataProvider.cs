using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Supportal.TargetDatabases.Execution;

/// <summary>Reads schema metadata from a target database. Discovery never grants access to anything it finds.</summary>
public class DatabaseMetadataProvider : IDatabaseMetadataProvider, ITransientDependency
{
    private readonly IDatabaseConnectionFactory _connectionFactory;

    public DatabaseMetadataProvider(IDatabaseConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public virtual Task<IReadOnlyList<string>> GetSchemasAsync(ResolvedDatabaseContext context, CancellationToken cancellationToken = default) =>
        RunAsync(context, (c, ct) => c.Provider.GetSchemasAsync(c.Connection, ct), cancellationToken);

    public virtual Task<IReadOnlyList<DiscoveredObject>> GetObjectsAsync(ResolvedDatabaseContext context, string? schema, CancellationToken cancellationToken = default) =>
        RunAsync(context, (c, ct) => c.Provider.GetObjectsAsync(c.Connection, schema, ct), cancellationToken);

    public virtual Task<DiscoveredTable?> DescribeTableAsync(ResolvedDatabaseContext context, string schema, string table, CancellationToken cancellationToken = default) =>
        RunAsync(context, (c, ct) => c.Provider.DescribeTableAsync(c.Connection, schema, table, ct), cancellationToken);

    private async Task<T> RunAsync<T>(ResolvedDatabaseContext context, Func<TargetDatabaseConnection, CancellationToken, Task<T>> action, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.OpenAsync(context, cancellationToken);
        try
        {
            return await action(connection, cancellationToken);
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            throw connection.Provider.TranslateException(ex);
        }
    }
}
