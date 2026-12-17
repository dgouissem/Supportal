using System.Collections.Concurrent;
using Supportal.TargetDatabases.Providers.Sqlite;
using Supportal.TargetDatabases.Secrets;

namespace Supportal.Infrastructure;

/// <summary>SQLite adapter that claims production readiness, for tests only.</summary>
public class TestSqliteProvider : SqliteDatabaseProvider
{
    public override bool IsProductionReady => true;
}

/// <summary>In-memory secret store standing in for a vault (prefix "config").</summary>
public class TestSecretStore : IDatabaseSecretStore
{
    private readonly ConcurrentDictionary<string, string> _secrets = new();

    public string Prefix => "config";
    public bool IsEnabled => true;
    public int ReadCount;

    public void Set(string name, string value) => _secrets[name] = value;

    public Task<string?> GetAsync(string name, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref ReadCount);
        return Task.FromResult(_secrets.TryGetValue(name, out var value) ? value : null);
    }
}
