namespace Supportal.TargetDatabases;

/// <summary>Bound from the "Supportal:TargetDatabases" configuration section.</summary>
public class SupportalTargetDatabaseOptions
{
    /// <summary>Registers the SQLite adapter. Development and automated tests only; never production-ready.</summary>
    public bool EnableSqliteProvider { get; set; }

    /// <summary>Allows <c>config:</c> secret references (read from host configuration). Development only.</summary>
    public bool AllowConfigurationSecrets { get; set; }

    /// <summary>Allows <c>env:</c> secret references (environment variables injected by the platform).</summary>
    public bool AllowEnvironmentSecrets { get; set; } = true;

    /// <summary>Azure Key Vault URI used for <c>kv:</c> references.</summary>
    public string? KeyVaultUri { get; set; }

    /// <summary>How long a secret value is cached in memory. Short so rotations are picked up quickly.</summary>
    public TimeSpan SecretCacheDuration { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>SQL Server: require TLS. Only disable for local development containers.</summary>
    public bool RequireEncryptedConnections { get; set; } = true;

    /// <summary>Interval of the background availability check. Zero disables it.</summary>
    public TimeSpan HealthCheckInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Retries for transient failures on idempotent reads only. Writes are never retried.</summary>
    public int ReadRetryCount { get; set; } = 1;
}
