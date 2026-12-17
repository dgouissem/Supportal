using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Supportal.Auditing;

public class DataModificationAuditLogDto : EntityDto<Guid>
{
    public DateTime CreationTime { get; set; }
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public Guid DatabaseContextId { get; set; }
    public string DatabaseContextName { get; set; } = default!;
    public string ApplicationName { get; set; } = default!;
    public DatabaseEnvironment Environment { get; set; }
    public DatabaseProviderType ProviderType { get; set; }
    public string? SchemaName { get; set; }
    public string? TableName { get; set; }
    public string? RecordKey { get; set; }
    public CorrectionOperationType Operation { get; set; }
    public Guid? PredefinedQueryId { get; set; }
    public int? QueryVersionNumber { get; set; }
    public Guid? DataCorrectionRequestId { get; set; }
    public string? IncidentReference { get; set; }
    public string? PreviousValuesJson { get; set; }
    public string? NewValuesJson { get; set; }
    public string? ApprovalInfo { get; set; }
    public OperationOutcome Outcome { get; set; }
    public int? AffectedRows { get; set; }
    public string? ErrorDetails { get; set; }
    public string? CorrelationId { get; set; }
}

public class DatabaseAccessAuditLogDto : EntityDto<Guid>
{
    public DateTime CreationTime { get; set; }
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public Guid? DatabaseContextId { get; set; }
    public string? DatabaseContextName { get; set; }
    public string? ApplicationName { get; set; }
    public DatabaseEnvironment? Environment { get; set; }
    public DataAccessType AccessType { get; set; }
    public string? SchemaName { get; set; }
    public string? TableName { get; set; }
    public string? RecordKey { get; set; }
    public Guid? PredefinedQueryId { get; set; }
    public int? QueryVersionNumber { get; set; }
    public int? RowCount { get; set; }
    public OperationOutcome Outcome { get; set; }
    public string? Details { get; set; }
    public string? CorrelationId { get; set; }
}

public class GetAuditLogsInput : PagedAndSortedResultRequestDto
{
    public string? UserName { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public string? ApplicationName { get; set; }
    public Guid? DatabaseContextId { get; set; }
    public DatabaseEnvironment? Environment { get; set; }
    public string? SchemaName { get; set; }
    public string? TableName { get; set; }
    public string? RecordKey { get; set; }
    public CorrectionOperationType? Operation { get; set; }
    public DataAccessType? AccessType { get; set; }
    public OperationOutcome? Outcome { get; set; }
    public string? IncidentReference { get; set; }
}

/// <summary>Read-only audit viewer. There are no update or delete endpoints for audit records.</summary>
public interface ISupportalAuditLogAppService : IApplicationService
{
    Task<PagedResultDto<DataModificationAuditLogDto>> GetModificationLogsAsync(GetAuditLogsInput input);
    Task<PagedResultDto<DatabaseAccessAuditLogDto>> GetAccessLogsAsync(GetAuditLogsInput input);
}
