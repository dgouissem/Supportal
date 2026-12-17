using Volo.Abp.Domain.Entities;
using Volo.Abp.Auditing;

namespace Supportal.Queries;

/// <summary>Append-only record of every predefined query execution (successful, failed or denied).</summary>
[DisableAuditing]
public class QueryExecutionLog : Entity<Guid>, IHasCreationTime
{
    public Guid DatabaseContextId { get; private set; }
    public string DatabaseContextName { get; private set; } = default!;
    public Guid PredefinedQueryId { get; private set; }
    public string QueryCode { get; private set; } = default!;
    public int? QueryVersionNumber { get; private set; }
    public Guid? UserId { get; private set; }
    public string? UserName { get; private set; }

    /// <summary>Parameters as JSON, with values of parameters flagged sensitive masked.</summary>
    public string? ParametersJson { get; private set; }
    public int RowCount { get; private set; }
    public bool Truncated { get; private set; }
    public long DurationMilliseconds { get; private set; }
    public QueryExecutionStatus Status { get; private set; }
    public string? ErrorMessage { get; private set; }
    public bool IsExport { get; private set; }
    public string? CorrelationId { get; private set; }
    public DateTime CreationTime { get; private set; }

    protected QueryExecutionLog()
    {
    }

    public QueryExecutionLog(
        Guid id,
        Guid databaseContextId,
        string databaseContextName,
        Guid predefinedQueryId,
        string queryCode,
        int? queryVersionNumber,
        Guid? userId,
        string? userName,
        string? parametersJson,
        bool isExport,
        string? correlationId,
        DateTime creationTime) : base(id)
    {
        DatabaseContextId = databaseContextId;
        DatabaseContextName = databaseContextName;
        PredefinedQueryId = predefinedQueryId;
        QueryCode = queryCode;
        QueryVersionNumber = queryVersionNumber;
        UserId = userId;
        UserName = userName;
        ParametersJson = parametersJson;
        IsExport = isExport;
        CorrelationId = correlationId;
        CreationTime = creationTime;
        Status = QueryExecutionStatus.Failed;
    }

    public void Complete(QueryExecutionStatus status, int rowCount, bool truncated, long durationMs, string? error)
    {
        Status = status;
        RowCount = rowCount;
        Truncated = truncated;
        DurationMilliseconds = durationMs;
        ErrorMessage = error?.Length > 2000 ? error[..2000] : error;
    }
}
