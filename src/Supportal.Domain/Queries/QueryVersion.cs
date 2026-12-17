using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Supportal.Queries;

/// <summary>An immutable revision of a predefined query. Only an approved version can execute.</summary>
public class QueryVersion : CreationAuditedEntity<Guid>
{
    public Guid PredefinedQueryId { get; private set; }
    public int VersionNumber { get; private set; }
    public QueryDefinitionType DefinitionType { get; private set; }
    public string? SqlText { get; private set; }
    public string? StoredProcedureName { get; private set; }
    public QueryVersionStatus Status { get; private set; }
    public string? ChangeNote { get; private set; }
    public string? CreatedByUserName { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public string? ReviewedByUserName { get; private set; }
    public DateTime? ReviewedTime { get; private set; }
    public string? ReviewComment { get; private set; }

    /// <summary>Comma-separated list of expected output columns (documentation and UI hints).</summary>
    public string? ExpectedColumns { get; private set; }

    public ICollection<QueryParameter> Parameters { get; private set; } = new List<QueryParameter>();

    protected QueryVersion()
    {
    }

    internal QueryVersion(
        Guid id,
        Guid predefinedQueryId,
        int versionNumber,
        QueryDefinitionType definitionType,
        string? sqlText,
        string? storedProcedureName,
        string? changeNote,
        string? expectedColumns,
        string? createdByUserName) : base(id)
    {
        PredefinedQueryId = predefinedQueryId;
        VersionNumber = versionNumber;
        DefinitionType = definitionType;
        SqlText = definitionType == QueryDefinitionType.Sql ? Check.NotNullOrWhiteSpace(sqlText, nameof(sqlText), QueryConsts.MaxSqlLength) : null;
        StoredProcedureName = definitionType == QueryDefinitionType.StoredProcedure
            ? Check.NotNullOrWhiteSpace(storedProcedureName, nameof(storedProcedureName), QueryConsts.MaxStoredProcedureLength)
            : null;
        ChangeNote = Check.Length(changeNote, nameof(changeNote), QueryConsts.MaxChangeNoteLength);
        ExpectedColumns = Check.Length(expectedColumns, nameof(expectedColumns), 2048);
        CreatedByUserName = createdByUserName;
        Status = QueryVersionStatus.Draft;
    }

    internal void SubmitForApproval()
    {
        EnsureStatus(QueryVersionStatus.Draft, QueryVersionStatus.Rejected);
        Status = QueryVersionStatus.PendingApproval;
    }

    internal void Approve(Guid reviewerId, string? reviewerName, string? comment, DateTime now)
    {
        EnsureStatus(QueryVersionStatus.PendingApproval, QueryVersionStatus.Draft);
        Status = QueryVersionStatus.Approved;
        SetReview(reviewerId, reviewerName, comment, now);
    }

    internal void Reject(Guid reviewerId, string? reviewerName, string? comment, DateTime now)
    {
        EnsureStatus(QueryVersionStatus.PendingApproval);
        Status = QueryVersionStatus.Rejected;
        SetReview(reviewerId, reviewerName, comment, now);
    }

    internal void Supersede()
    {
        if (Status == QueryVersionStatus.Approved)
        {
            Status = QueryVersionStatus.Superseded;
        }
    }

    private void SetReview(Guid reviewerId, string? reviewerName, string? comment, DateTime now)
    {
        ReviewedBy = reviewerId;
        ReviewedByUserName = reviewerName;
        ReviewedTime = now;
        ReviewComment = Check.Length(comment, nameof(comment), QueryConsts.MaxChangeNoteLength);
    }

    private void EnsureStatus(params QueryVersionStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new BusinessException(SupportalErrorCodes.QueryVersionNotApprovable).WithData("status", Status);
        }
    }
}
