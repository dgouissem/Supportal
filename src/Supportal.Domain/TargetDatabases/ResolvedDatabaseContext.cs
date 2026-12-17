using Supportal.DatabaseContexts;

namespace Supportal.TargetDatabases;

/// <summary>
/// Immutable, per-operation snapshot of a validated database context. Created once by
/// <see cref="IDatabaseContextResolver"/> and passed through the whole operation so the target
/// cannot change midway. Contains a secret <em>reference</em>, never a connection string.
/// </summary>
public sealed record ResolvedDatabaseContext(
    Guid Id,
    string Code,
    string Name,
    string ApplicationName,
    DatabaseEnvironment Environment,
    DatabaseProviderType ProviderType,
    int ConfigurationVersion,
    DatabaseAccessIntent Intent,
    string SecretReference,
    int ConnectionTimeoutSeconds,
    int CommandTimeoutSeconds,
    int MaxQueryExecutionSeconds,
    int MaxResultRows,
    int DefaultPageSize,
    int MaxAffectedRecords)
{
    public bool IsProduction => Environment == DatabaseEnvironment.Production;

    public string DisplayPath => $"{ApplicationName} / {Environment} / {Name}";

    public override string ToString() => $"{Code} ({DisplayPath}, {Intent})";
}
