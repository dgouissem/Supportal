namespace Supportal.DatabaseContexts;

public static class DatabaseContextConsts
{
    public const int MaxCodeLength = 64;
    public const int MaxNameLength = 128;
    public const int MaxDescriptionLength = 1024;
    public const int MaxApplicationNameLength = 128;
    public const int MaxServerIdentifierLength = 256;
    public const int MaxDatabaseNameLength = 128;
    public const int MaxSecretReferenceLength = 512;
    public const int MaxHealthMessageLength = 1024;

    /// <summary>Codes are used in URLs and confirmations, so keep them simple.</summary>
    public const string CodeRegex = "^[A-Za-z0-9][A-Za-z0-9_.-]{1,63}$";

    /// <summary>
    /// A secret reference names a secret in a store; it is never a connection string.
    /// <c>kv:</c> = Azure Key Vault, <c>env:</c> = environment variable, <c>config:</c> = host configuration (development only).
    /// </summary>
    public const string SecretReferenceRegex = "^(kv|env|config):[A-Za-z0-9][A-Za-z0-9_.-]{0,126}$";

    public const int DefaultConnectionTimeoutSeconds = 15;
    public const int DefaultCommandTimeoutSeconds = 30;
    public const int DefaultMaxQueryExecutionSeconds = 60;
    public const int DefaultMaxResultRows = 1000;
    public const int DefaultPageSize = 25;

    public const int MaxAllowedResultRows = 50_000;
    public const int MaxAllowedTimeoutSeconds = 600;
    public const int MaxAllowedPageSize = 500;
}
