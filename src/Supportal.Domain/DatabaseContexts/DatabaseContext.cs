using System.Text.RegularExpressions;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Supportal.DatabaseContexts;

/// <summary>
/// A logical, configured connection to one target database (for example "Customer Portal / Production / Customer Portal DB").
/// Holds no raw credentials: only references to secrets stored in a vault.
/// </summary>
public class DatabaseContext : FullAuditedAggregateRoot<Guid>
{
    public string Code { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public string? Description { get; private set; }
    public string ApplicationName { get; private set; } = default!;
    public DatabaseEnvironment Environment { get; private set; }
    public DatabaseProviderType ProviderType { get; private set; }

    /// <summary>Informational server/host label shown to admins. The real address lives only in the secret.</summary>
    public string ServerIdentifier { get; private set; } = default!;
    public string DatabaseName { get; private set; } = default!;

    public int ConnectionTimeoutSeconds { get; private set; }
    public int CommandTimeoutSeconds { get; private set; }
    public int MaxQueryExecutionSeconds { get; private set; }
    public int MaxResultRows { get; private set; }
    public int DefaultPageSize { get; private set; }

    /// <summary>Upper bound for rows touched by one write in this context.</summary>
    public int MaxAffectedRecords { get; private set; }

    public DatabaseContextStatus Status { get; private set; }
    public DatabaseAvailabilityStatus Availability { get; private set; }
    public DateTime? LastHealthCheckTime { get; private set; }
    public string? LastHealthCheckMessage { get; private set; }

    /// <summary>Per-context write kill switch.</summary>
    public bool IsWriteDisabled { get; private set; }

    /// <summary>Incremented on every configuration change; corrections are bound to the version they were prepared against.</summary>
    public int ConfigurationVersion { get; private set; }

    public ICollection<DatabaseConnectionSecretReference> SecretReferences { get; private set; } = new List<DatabaseConnectionSecretReference>();

    protected DatabaseContext()
    {
    }

    public DatabaseContext(
        Guid id,
        string code,
        string name,
        string applicationName,
        DatabaseEnvironment environment,
        DatabaseProviderType providerType,
        string serverIdentifier,
        string databaseName) : base(id)
    {
        SetCode(code);
        SetIdentity(name, applicationName, environment, serverIdentifier, databaseName);
        ProviderType = providerType;
        ConnectionTimeoutSeconds = DatabaseContextConsts.DefaultConnectionTimeoutSeconds;
        CommandTimeoutSeconds = DatabaseContextConsts.DefaultCommandTimeoutSeconds;
        MaxQueryExecutionSeconds = DatabaseContextConsts.DefaultMaxQueryExecutionSeconds;
        MaxResultRows = DatabaseContextConsts.DefaultMaxResultRows;
        DefaultPageSize = DatabaseContextConsts.DefaultPageSize;
        MaxAffectedRecords = 1;
        Status = DatabaseContextStatus.Draft;
        Availability = DatabaseAvailabilityStatus.Unknown;
        ConfigurationVersion = 1;
    }

    public bool IsProduction => Environment == DatabaseEnvironment.Production;
    public bool IsUsable => Status == DatabaseContextStatus.Active && !IsDeleted;

    public string DisplayPath => $"{ApplicationName} / {Environment} / {Name}";

    internal void SetCode(string code)
    {
        Check.NotNullOrWhiteSpace(code, nameof(code), DatabaseContextConsts.MaxCodeLength);
        if (!Regex.IsMatch(code, DatabaseContextConsts.CodeRegex))
        {
            throw new ArgumentException($"Invalid context code '{code}'.", nameof(code));
        }

        Code = code;
    }

    public void SetIdentity(string name, string applicationName, DatabaseEnvironment environment, string serverIdentifier, string databaseName)
    {
        EnsureNotArchived();
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), DatabaseContextConsts.MaxNameLength);
        ApplicationName = Check.NotNullOrWhiteSpace(applicationName, nameof(applicationName), DatabaseContextConsts.MaxApplicationNameLength);
        ServerIdentifier = Check.NotNullOrWhiteSpace(serverIdentifier, nameof(serverIdentifier), DatabaseContextConsts.MaxServerIdentifierLength);
        DatabaseName = Check.NotNullOrWhiteSpace(databaseName, nameof(databaseName), DatabaseContextConsts.MaxDatabaseNameLength);
        Environment = environment;
        BumpVersion();
    }

    public void SetDescription(string? description)
    {
        Description = Check.Length(description, nameof(description), DatabaseContextConsts.MaxDescriptionLength);
    }

    public void SetProvider(DatabaseProviderType providerType)
    {
        EnsureNotArchived();
        if (ProviderType != providerType)
        {
            ProviderType = providerType;
            BumpVersion();
        }
    }

    public void SetExecutionLimits(
        int connectionTimeoutSeconds,
        int commandTimeoutSeconds,
        int maxQueryExecutionSeconds,
        int maxResultRows,
        int defaultPageSize,
        int maxAffectedRecords)
    {
        EnsureNotArchived();
        ConnectionTimeoutSeconds = Check.Range(connectionTimeoutSeconds, nameof(connectionTimeoutSeconds), 1, DatabaseContextConsts.MaxAllowedTimeoutSeconds);
        CommandTimeoutSeconds = Check.Range(commandTimeoutSeconds, nameof(commandTimeoutSeconds), 1, DatabaseContextConsts.MaxAllowedTimeoutSeconds);
        MaxQueryExecutionSeconds = Check.Range(maxQueryExecutionSeconds, nameof(maxQueryExecutionSeconds), 1, DatabaseContextConsts.MaxAllowedTimeoutSeconds);
        MaxResultRows = Check.Range(maxResultRows, nameof(maxResultRows), 1, DatabaseContextConsts.MaxAllowedResultRows);
        DefaultPageSize = Check.Range(defaultPageSize, nameof(defaultPageSize), 1, DatabaseContextConsts.MaxAllowedPageSize);
        MaxAffectedRecords = Check.Range(maxAffectedRecords, nameof(maxAffectedRecords), 1, 10_000);
        BumpVersion();
    }

    public void SetSecretReference(SecretPurpose purpose, string? secretName)
    {
        EnsureNotArchived();
        var existing = SecretReferences.FirstOrDefault(x => x.Purpose == purpose);
        if (string.IsNullOrWhiteSpace(secretName))
        {
            if (existing != null)
            {
                SecretReferences.Remove(existing);
                BumpVersion();
            }

            return;
        }

        if (!Regex.IsMatch(secretName, DatabaseContextConsts.SecretReferenceRegex))
        {
            // Protects against an admin pasting a raw connection string into a reference field.
            throw new BusinessException(SupportalErrorCodes.SecretReferenceInvalid);
        }

        if (existing == null)
        {
            SecretReferences.Add(new DatabaseConnectionSecretReference(Id, purpose, secretName));
            BumpVersion();
        }
        else if (existing.SecretName != secretName)
        {
            existing.ChangeSecretName(secretName);
            BumpVersion();
        }
    }

    public string? GetSecretReference(SecretPurpose purpose)
    {
        return SecretReferences.FirstOrDefault(x => x.Purpose == purpose)?.SecretName;
    }

    public void Activate()
    {
        EnsureNotArchived();
        if (GetSecretReference(SecretPurpose.Read) == null)
        {
            throw new BusinessException(SupportalErrorCodes.SecretReferenceMissing).WithData("purpose", SecretPurpose.Read);
        }

        Status = DatabaseContextStatus.Active;
        BumpVersion();
    }

    public void Deactivate()
    {
        EnsureNotArchived();
        Status = DatabaseContextStatus.Inactive;
        BumpVersion();
    }

    public void Archive()
    {
        Status = DatabaseContextStatus.Archived;
        IsWriteDisabled = true;
        BumpVersion();
    }

    public void DisableWrites()
    {
        IsWriteDisabled = true;
        BumpVersion();
    }

    public void EnableWrites()
    {
        EnsureNotArchived();
        IsWriteDisabled = false;
        BumpVersion();
    }

    /// <summary>Health results do not change the configuration version: they are observations, not configuration.</summary>
    public void RecordHealth(DatabaseAvailabilityStatus availability, string? message, DateTime checkedAt)
    {
        Availability = availability;
        LastHealthCheckTime = checkedAt;
        LastHealthCheckMessage = message?.Length > DatabaseContextConsts.MaxHealthMessageLength
            ? message[..DatabaseContextConsts.MaxHealthMessageLength]
            : message;
    }

    private void BumpVersion()
    {
        ConfigurationVersion++;
    }

    private void EnsureNotArchived()
    {
        if (Status == DatabaseContextStatus.Archived)
        {
            throw new BusinessException(SupportalErrorCodes.ContextArchived).WithData("code", Code);
        }
    }
}
