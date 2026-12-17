using System.Data.Common;
using Supportal.DatabaseContexts;
using Supportal.Metadata;

namespace Supportal.TargetDatabases;

/// <summary>
/// Resolves a context id into an immutable, validated <see cref="ResolvedDatabaseContext"/>:
/// it exists, is active, its provider is enabled and (for writes) writes are allowed globally and for the context.
/// Authorization of the current user is checked separately by <see cref="IDatabasePermissionValidator"/>.
/// </summary>
public interface IDatabaseContextResolver
{
    Task<ResolvedDatabaseContext> ResolveAsync(Guid contextId, DatabaseAccessIntent intent, CancellationToken cancellationToken = default);
}

/// <summary>Returns connection secrets by reference. Implementations must never log secret values.</summary>
public interface IDatabaseSecretProvider
{
    /// <summary>True when this provider handles the reference (for example by prefix <c>kv:</c>).</summary>
    bool CanResolve(string secretReference);

    Task<string> GetSecretAsync(string secretReference, CancellationToken cancellationToken = default);

    /// <summary>Drops any cached value so the next call reads the (possibly rotated) secret.</summary>
    void Invalidate(string secretReference);
}

/// <summary>SQL generation rules for one engine. Identifiers passed in have already been allowlisted.</summary>
public interface ISqlDialect
{
    string ParameterPrefix { get; }
    string QuoteIdentifier(string identifier);
    string QualifiedTableName(string schema, string table);

    /// <summary>Appends paging to a statement that already has an ORDER BY.</summary>
    string ApplyPaging(string orderedSelect, string skipParameter, string takeParameter);

    /// <summary>Escape character used with LIKE.</summary>
    char LikeEscapeCharacter { get; }
}

/// <summary>Adapter for one database engine. Provider-specific code lives only behind this interface.</summary>
public interface IDatabaseProvider
{
    DatabaseProviderType ProviderType { get; }

    /// <summary>Only security-tested adapters may be used for production contexts.</summary>
    bool IsProductionReady { get; }

    ISqlDialect Dialect { get; }

    bool SupportsStoredProcedures { get; }

    /// <summary>
    /// Creates (does not open) a connection, enforcing provider-level security settings (encryption,
    /// timeouts, application name). The connection string is never returned to callers.
    /// </summary>
    DbConnection CreateConnection(string connectionString, ResolvedDatabaseContext context);

    /// <summary>Puts a freshly opened connection/transaction into the strictest read-only mode the engine supports.</summary>
    Task PrepareReadOnlyAsync(DbConnection connection, DbTransaction transaction, CancellationToken cancellationToken);

    Task<string?> GetServerVersionAsync(DbConnection connection, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetSchemasAsync(DbConnection connection, CancellationToken cancellationToken);
    Task<IReadOnlyList<DiscoveredObject>> GetObjectsAsync(DbConnection connection, string? schema, CancellationToken cancellationToken);
    Task<DiscoveredTable?> DescribeTableAsync(DbConnection connection, string schema, string table, CancellationToken cancellationToken);

    /// <summary>Maps a provider exception to a safe exception (no connection details, no SQL text).</summary>
    Exception TranslateException(Exception exception);

    /// <summary>Whether the error is transient. Only idempotent reads are retried.</summary>
    bool IsTransient(Exception exception);

    /// <summary>Whether the error means the credential was rejected (a rotated secret may need to be re-read).</summary>
    bool IsAuthenticationFailure(Exception exception);
}

public interface IDatabaseProviderRegistry
{
    IReadOnlyList<IDatabaseProvider> Providers { get; }
    IDatabaseProvider? Find(DatabaseProviderType providerType);
    IDatabaseProvider Get(DatabaseProviderType providerType);
}

/// <summary>An opened connection bound to exactly one resolved context for its whole lifetime.</summary>
public sealed class TargetDatabaseConnection : IAsyncDisposable
{
    public ResolvedDatabaseContext Context { get; }
    public IDatabaseProvider Provider { get; }
    public DbConnection Connection { get; }

    public TargetDatabaseConnection(ResolvedDatabaseContext context, IDatabaseProvider provider, DbConnection connection)
    {
        Context = context;
        Provider = provider;
        Connection = connection;
    }

    public async ValueTask DisposeAsync()
    {
        await Connection.DisposeAsync();
    }
}

public interface IDatabaseConnectionFactory
{
    Task<TargetDatabaseConnection> OpenAsync(ResolvedDatabaseContext context, CancellationToken cancellationToken = default);
}

public interface IDatabaseMetadataProvider
{
    Task<IReadOnlyList<string>> GetSchemasAsync(ResolvedDatabaseContext context, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DiscoveredObject>> GetObjectsAsync(ResolvedDatabaseContext context, string? schema, CancellationToken cancellationToken = default);
    Task<DiscoveredTable?> DescribeTableAsync(ResolvedDatabaseContext context, string schema, string table, CancellationToken cancellationToken = default);
}

public interface IDatabaseQueryExecutor
{
    Task<ConnectionTestResult> TestConnectionAsync(ResolvedDatabaseContext context, CancellationToken cancellationToken = default);

    /// <summary>Runs an approved read-only query inside a transaction that is always rolled back.</summary>
    Task<TabularResult> ExecuteReadAsync(ResolvedDatabaseContext context, QueryCommand command, int maxRows, CancellationToken cancellationToken = default);

    /// <summary>Runs an approved modification inside a transaction; rolls back if more than <paramref name="maxAffectedRows"/> rows change.</summary>
    Task<int> ExecuteModificationAsync(ResolvedDatabaseContext context, QueryCommand command, int maxAffectedRows, CancellationToken cancellationToken = default);
}

public interface IDatabaseRecordManager
{
    Task<TabularResult> QueryAsync(ResolvedDatabaseContext context, TableDescriptor table, RecordQuery query, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, object?>?> GetAsync(ResolvedDatabaseContext context, TableDescriptor table, RecordKey key, CancellationToken cancellationToken = default);

    Task<int> InsertAsync(ResolvedDatabaseContext context, TableDescriptor table, IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates one record. <paramref name="expectedValues"/> are compared in the WHERE clause (optimistic concurrency):
    /// if the row changed since it was read, zero rows are affected and a conflict is raised.
    /// </summary>
    Task<int> UpdateAsync(
        ResolvedDatabaseContext context,
        TableDescriptor table,
        RecordKey key,
        IReadOnlyDictionary<string, object?> newValues,
        IReadOnlyDictionary<string, object?> expectedValues,
        int maxAffectedRows,
        CancellationToken cancellationToken = default);

    Task<int> DeleteAsync(
        ResolvedDatabaseContext context,
        TableDescriptor table,
        RecordKey key,
        IReadOnlyDictionary<string, object?> expectedValues,
        int maxAffectedRows,
        CancellationToken cancellationToken = default);
}

/// <summary>Per-user authorization across the context, table, column, operation and query levels.</summary>
public interface IDatabasePermissionValidator
{
    Task<ContextAccess> GetAccessAsync(Guid contextId);
    Task<IReadOnlyList<Guid>> GetAccessibleContextIdsAsync();
    Task<ContextAccess> CheckAsync(Guid contextId, ContextCapability capability);
    Task CheckTableAsync(ContextAccess access, AuthorizedTable table, RecordOperation operation);
    Task<bool> IsTableAllowedAsync(ContextAccess access, AuthorizedTable table, RecordOperation operation);
}
