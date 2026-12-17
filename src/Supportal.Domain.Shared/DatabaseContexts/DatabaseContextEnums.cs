namespace Supportal.DatabaseContexts;

public enum DatabaseEnvironment
{
    Development = 0,
    Testing = 1,
    Staging = 2,
    Production = 3,
    Other = 9
}

/// <summary>
/// Supported target database engines. A provider is only usable when an adapter is registered
/// and the provider is enabled in <c>DatabaseProviderConfiguration</c>.
/// </summary>
public enum DatabaseProviderType
{
    SqlServer = 1,
    PostgreSql = 2,
    MySql = 3,
    Oracle = 4,

    /// <summary>Development/test only. Never enable for production contexts.</summary>
    Sqlite = 99
}

public enum DatabaseContextStatus
{
    Draft = 0,
    Active = 1,
    Inactive = 2,
    Archived = 3
}

public enum DatabaseAvailabilityStatus
{
    Unknown = 0,
    Available = 1,
    Degraded = 2,
    Unavailable = 3
}

/// <summary>Which credential a connection is opened with.</summary>
public enum DatabaseAccessIntent
{
    Read = 0,
    Write = 1
}

public enum SecretPurpose
{
    Read = 0,
    Write = 1
}

public enum DatabaseContextChangeType
{
    Created = 0,
    Updated = 1,
    Activated = 2,
    Deactivated = 3,
    Archived = 4,
    WritesDisabled = 5,
    WritesEnabled = 6,
    SecretReferenceChanged = 7,
    PermissionChanged = 8,
    ConnectionTested = 9
}

/// <summary>Who a context grant applies to, mirroring ABP's permission providers.</summary>
public static class PermissionGrantProviderNames
{
    public const string User = "U";
    public const string Role = "R";
}
