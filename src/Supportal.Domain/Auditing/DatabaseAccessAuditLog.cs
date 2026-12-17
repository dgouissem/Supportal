using Supportal.DatabaseContexts;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace Supportal.Auditing;

/// <summary>Immutable record of read access (browse, view, query, export), connection tests and denied attempts.</summary>
[DisableAuditing]
public class DatabaseAccessAuditLog : Entity<Guid>, IHasCreationTime
{
    public DateTime CreationTime { get; private set; }
    public Guid? UserId { get; private set; }
    public string? UserName { get; private set; }
    public Guid? DatabaseContextId { get; private set; }
    public string? DatabaseContextName { get; private set; }
    public string? ApplicationName { get; private set; }
    public DatabaseEnvironment? Environment { get; private set; }
    public DataAccessType AccessType { get; private set; }
    public string? SchemaName { get; private set; }
    public string? TableName { get; private set; }
    public string? RecordKey { get; private set; }
    public Guid? PredefinedQueryId { get; private set; }
    public int? QueryVersionNumber { get; private set; }
    public int? RowCount { get; private set; }
    public OperationOutcome Outcome { get; private set; }
    public string? Details { get; private set; }
    public string? CorrelationId { get; private set; }

    protected DatabaseAccessAuditLog()
    {
    }

    public DatabaseAccessAuditLog(
        Guid id,
        DateTime creationTime,
        Guid? userId,
        string? userName,
        Guid? databaseContextId,
        string? databaseContextName,
        string? applicationName,
        DatabaseEnvironment? environment,
        DataAccessType accessType,
        OperationOutcome outcome,
        string? schemaName = null,
        string? tableName = null,
        string? recordKey = null,
        Guid? predefinedQueryId = null,
        int? queryVersionNumber = null,
        int? rowCount = null,
        string? details = null,
        string? correlationId = null) : base(id)
    {
        CreationTime = creationTime;
        UserId = userId;
        UserName = userName;
        DatabaseContextId = databaseContextId;
        DatabaseContextName = databaseContextName;
        ApplicationName = applicationName;
        Environment = environment;
        AccessType = accessType;
        Outcome = outcome;
        SchemaName = schemaName;
        TableName = tableName;
        RecordKey = recordKey?.Length > 2048 ? recordKey[..2048] : recordKey;
        PredefinedQueryId = predefinedQueryId;
        QueryVersionNumber = queryVersionNumber;
        RowCount = rowCount;
        Details = details?.Length > 4000 ? details[..4000] : details;
        CorrelationId = correlationId;
    }
}
