using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace Supportal.Auditing;

/// <summary>
/// Immutable record of every attempted write against a target database. Exposed read-only; no application
/// service updates or deletes these rows.
/// </summary>
[DisableAuditing]
public class DataModificationAuditLog : Entity<Guid>, IHasCreationTime
{
    public DateTime CreationTime { get; private set; }
    public Guid? UserId { get; private set; }
    public string? UserName { get; private set; }
    public Guid DatabaseContextId { get; private set; }
    public string DatabaseContextName { get; private set; } = default!;
    public string ApplicationName { get; private set; } = default!;
    public DatabaseEnvironment Environment { get; private set; }
    public DatabaseProviderType ProviderType { get; private set; }
    public string? SchemaName { get; private set; }
    public string? TableName { get; private set; }
    public string? RecordKey { get; private set; }
    public CorrectionOperationType Operation { get; private set; }
    public Guid? PredefinedQueryId { get; private set; }
    public int? QueryVersionNumber { get; private set; }
    public Guid? DataCorrectionRequestId { get; private set; }
    public string? IncidentReference { get; private set; }

    /// <summary>JSON of column → value. Sensitive columns are masked before storage.</summary>
    public string? PreviousValuesJson { get; private set; }
    public string? NewValuesJson { get; private set; }
    public string? ApprovalInfo { get; private set; }
    public OperationOutcome Outcome { get; private set; }
    public int? AffectedRows { get; private set; }
    public string? ErrorDetails { get; private set; }
    public string? CorrelationId { get; private set; }

    protected DataModificationAuditLog()
    {
    }

    public DataModificationAuditLog(
        Guid id,
        DateTime creationTime,
        Guid? userId,
        string? userName,
        Guid databaseContextId,
        string databaseContextName,
        string applicationName,
        DatabaseEnvironment environment,
        DatabaseProviderType providerType,
        string? schemaName,
        string? tableName,
        string? recordKey,
        CorrectionOperationType operation,
        Guid? predefinedQueryId,
        int? queryVersionNumber,
        Guid? dataCorrectionRequestId,
        string? incidentReference,
        string? previousValuesJson,
        string? newValuesJson,
        string? approvalInfo,
        OperationOutcome outcome,
        int? affectedRows,
        string? errorDetails,
        string? correlationId) : base(id)
    {
        CreationTime = creationTime;
        UserId = userId;
        UserName = userName;
        DatabaseContextId = databaseContextId;
        DatabaseContextName = databaseContextName;
        ApplicationName = applicationName;
        Environment = environment;
        ProviderType = providerType;
        SchemaName = schemaName;
        TableName = tableName;
        RecordKey = Truncate(recordKey, 2048);
        Operation = operation;
        PredefinedQueryId = predefinedQueryId;
        QueryVersionNumber = queryVersionNumber;
        DataCorrectionRequestId = dataCorrectionRequestId;
        IncidentReference = incidentReference;
        PreviousValuesJson = previousValuesJson;
        NewValuesJson = newValuesJson;
        ApprovalInfo = Truncate(approvalInfo, 1024);
        Outcome = outcome;
        AffectedRows = affectedRows;
        ErrorDetails = Truncate(errorDetails, 4000);
        CorrelationId = correlationId;
    }

    private static string? Truncate(string? value, int max) => value?.Length > max ? value[..max] : value;
}
