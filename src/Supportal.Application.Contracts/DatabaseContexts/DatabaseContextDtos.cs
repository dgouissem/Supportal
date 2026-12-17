using System.ComponentModel.DataAnnotations;
using Supportal.Metadata;
using Volo.Abp.Application.Dtos;

namespace Supportal.DatabaseContexts;

/// <summary>Admin view of a context. Contains secret references (vault pointers), never secret values.</summary>
public class DatabaseContextDto : FullAuditedEntityDto<Guid>
{
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string ApplicationName { get; set; } = default!;
    public DatabaseEnvironment Environment { get; set; }
    public DatabaseProviderType ProviderType { get; set; }
    public string ServerIdentifier { get; set; } = default!;
    public string DatabaseName { get; set; } = default!;
    public string? ReadSecretReference { get; set; }
    public string? WriteSecretReference { get; set; }
    public int ConnectionTimeoutSeconds { get; set; }
    public int CommandTimeoutSeconds { get; set; }
    public int MaxQueryExecutionSeconds { get; set; }
    public int MaxResultRows { get; set; }
    public int DefaultPageSize { get; set; }
    public int MaxAffectedRecords { get; set; }
    public DatabaseContextStatus Status { get; set; }
    public DatabaseAvailabilityStatus Availability { get; set; }
    public DateTime? LastHealthCheckTime { get; set; }
    public string? LastHealthCheckMessage { get; set; }
    public bool IsWriteDisabled { get; set; }
    public int ConfigurationVersion { get; set; }
    public string ConcurrencyStamp { get; set; } = default!;
}

public class GetDatabaseContextsInput : PagedAndSortedResultRequestDto
{
    public string? Filter { get; set; }
    public string? ApplicationName { get; set; }
    public DatabaseEnvironment? Environment { get; set; }
    public DatabaseContextStatus? Status { get; set; }
}

public class CreateUpdateDatabaseContextDto
{
    [Required]
    [RegularExpression(DatabaseContextConsts.CodeRegex)]
    [StringLength(DatabaseContextConsts.MaxCodeLength)]
    public string Code { get; set; } = default!;

    [Required, StringLength(DatabaseContextConsts.MaxNameLength)]
    public string Name { get; set; } = default!;

    [StringLength(DatabaseContextConsts.MaxDescriptionLength)]
    public string? Description { get; set; }

    [Required, StringLength(DatabaseContextConsts.MaxApplicationNameLength)]
    public string ApplicationName { get; set; } = default!;

    public DatabaseEnvironment Environment { get; set; }
    public DatabaseProviderType ProviderType { get; set; } = DatabaseProviderType.SqlServer;

    [Required, StringLength(DatabaseContextConsts.MaxServerIdentifierLength)]
    public string ServerIdentifier { get; set; } = default!;

    [Required, StringLength(DatabaseContextConsts.MaxDatabaseNameLength)]
    public string DatabaseName { get; set; } = default!;

    /// <summary>Reference such as <c>kv:billing-prod-read</c>. Raw connection strings are rejected.</summary>
    [RegularExpression(DatabaseContextConsts.SecretReferenceRegex)]
    [StringLength(DatabaseContextConsts.MaxSecretReferenceLength)]
    public string? ReadSecretReference { get; set; }

    [RegularExpression(DatabaseContextConsts.SecretReferenceRegex)]
    [StringLength(DatabaseContextConsts.MaxSecretReferenceLength)]
    public string? WriteSecretReference { get; set; }

    [Range(1, DatabaseContextConsts.MaxAllowedTimeoutSeconds)]
    public int ConnectionTimeoutSeconds { get; set; } = DatabaseContextConsts.DefaultConnectionTimeoutSeconds;

    [Range(1, DatabaseContextConsts.MaxAllowedTimeoutSeconds)]
    public int CommandTimeoutSeconds { get; set; } = DatabaseContextConsts.DefaultCommandTimeoutSeconds;

    [Range(1, DatabaseContextConsts.MaxAllowedTimeoutSeconds)]
    public int MaxQueryExecutionSeconds { get; set; } = DatabaseContextConsts.DefaultMaxQueryExecutionSeconds;

    [Range(1, DatabaseContextConsts.MaxAllowedResultRows)]
    public int MaxResultRows { get; set; } = DatabaseContextConsts.DefaultMaxResultRows;

    [Range(1, DatabaseContextConsts.MaxAllowedPageSize)]
    public int DefaultPageSize { get; set; } = DatabaseContextConsts.DefaultPageSize;

    [Range(1, 10_000)]
    public int MaxAffectedRecords { get; set; } = 1;

    public string? ConcurrencyStamp { get; set; }
}

public class ConnectionTestResultDto
{
    public bool Success { get; set; }
    public long ElapsedMilliseconds { get; set; }
    public string Message { get; set; } = default!;
    public string? ServerVersion { get; set; }
    public DatabaseAvailabilityStatus Availability { get; set; }
}

public class DatabaseContextHistoryDto : EntityDto<Guid>
{
    public int ConfigurationVersion { get; set; }
    public DatabaseContextChangeType ChangeType { get; set; }
    public string? ChangedByUserName { get; set; }
    public string SnapshotJson { get; set; } = default!;
    public string? Comment { get; set; }
    public DateTime CreationTime { get; set; }
}

public class DatabaseContextPermissionDto : EntityDto<Guid>
{
    public Guid DatabaseContextId { get; set; }
    public string ProviderName { get; set; } = default!;
    public string ProviderKey { get; set; } = default!;
    public string? DisplayName { get; set; }
    public TableOperations AllowedOperations { get; set; }
    public bool CanExecuteQueries { get; set; }
    public bool CanExportResults { get; set; }
    public bool CanApprove { get; set; }
    public bool CanViewSensitiveData { get; set; }
}

public class SetDatabaseContextPermissionDto
{
    [Required, RegularExpression("^(U|R)$")]
    public string ProviderName { get; set; } = default!;

    [Required, StringLength(256)]
    public string ProviderKey { get; set; } = default!;

    public TableOperations AllowedOperations { get; set; } = TableOperations.View;
    public bool CanExecuteQueries { get; set; }
    public bool CanExportResults { get; set; }
    public bool CanApprove { get; set; }
    public bool CanViewSensitiveData { get; set; }
}

public class ChangeContextStateInput
{
    [StringLength(1024)]
    public string? Comment { get; set; }
}

/// <summary>What the context selector shows. No server, database or secret details.</summary>
public class SelectableDatabaseContextDto : EntityDto<Guid>
{
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string ApplicationName { get; set; } = default!;
    public DatabaseEnvironment Environment { get; set; }
    public DatabaseProviderType ProviderType { get; set; }
    public DatabaseAvailabilityStatus Availability { get; set; }
    public bool IsProduction { get; set; }
    public bool IsWriteDisabled { get; set; }
    public bool CanBrowse { get; set; }
    public bool CanCreate { get; set; }
    public bool CanUpdate { get; set; }
    public bool CanDelete { get; set; }
    public bool CanExecuteQueries { get; set; }
    public bool CanExport { get; set; }
    public bool CanApprove { get; set; }
    public bool CanViewSensitive { get; set; }
    public string DisplayPath { get; set; } = default!;
}

public class DatabaseProviderConfigurationDto : EntityDto<Guid>
{
    public DatabaseProviderType ProviderType { get; set; }
    public bool IsEnabled { get; set; }
    public bool IsSecurityTested { get; set; }
    public bool IsImplemented { get; set; }
    public bool IsProductionReady { get; set; }
    public string? Notes { get; set; }
}

public class UpdateDatabaseProviderConfigurationDto
{
    public bool IsEnabled { get; set; }
    public bool IsSecurityTested { get; set; }

    [StringLength(1024)]
    public string? Notes { get; set; }
}
