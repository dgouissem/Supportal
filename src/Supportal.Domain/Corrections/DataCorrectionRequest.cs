using System.Security.Cryptography;
using System.Text;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Supportal.Corrections;

/// <summary>
/// A proposed change to one record (or one approved modification query) in one database context.
/// The request is bound to the context, its configuration version, the record key and the proposed values
/// through <see cref="PayloadHash"/>; any change after approval invalidates the approval.
/// </summary>
public class DataCorrectionRequest : FullAuditedAggregateRoot<Guid>
{
    public Guid DatabaseContextId { get; private set; }
    public string DatabaseContextName { get; private set; } = default!;
    public string ApplicationName { get; private set; } = default!;
    public DatabaseEnvironment Environment { get; private set; }
    public int ContextConfigurationVersion { get; private set; }

    public CorrectionOperationType Operation { get; private set; }

    public Guid? AuthorizedTableId { get; private set; }
    public string? SchemaName { get; private set; }
    public string? TableName { get; private set; }

    /// <summary>Primary key of the target record as canonical JSON (column → invariant string).</summary>
    public string? RecordKeyJson { get; private set; }

    /// <summary>
    /// Values of the table's concurrency token columns (for example a rowversion) read when the change was prepared.
    /// The write only succeeds if they are unchanged, so any concurrent edit of the row is detected.
    /// </summary>
    public string? ConcurrencyTokensJson { get; private set; }

    public Guid? PredefinedQueryId { get; private set; }
    public int? QueryVersionNumber { get; private set; }
    public string? QueryParametersJson { get; private set; }

    public string IncidentReference { get; private set; } = default!;
    public string Justification { get; private set; } = default!;

    public RiskLevel RiskLevel { get; private set; }
    public bool RequiresApproval { get; private set; }
    public CorrectionStatus Status { get; private set; }

    public Guid RequesterId { get; private set; }
    public string? RequesterUserName { get; private set; }

    public string PayloadHash { get; private set; } = default!;

    public DateTime? ExecutedTime { get; private set; }
    public Guid? ExecutedByUserId { get; private set; }
    public int? AffectedRows { get; private set; }
    public string? ExecutionError { get; private set; }
    public string? CorrelationId { get; private set; }

    public ICollection<DataCorrectionDetail> Details { get; private set; } = new List<DataCorrectionDetail>();
    public ICollection<DataCorrectionApproval> Approvals { get; private set; } = new List<DataCorrectionApproval>();

    protected DataCorrectionRequest()
    {
    }

    public DataCorrectionRequest(
        Guid id,
        DatabaseContext context,
        CorrectionOperationType operation,
        Guid requesterId,
        string? requesterUserName,
        string incidentReference,
        string justification) : base(id)
    {
        DatabaseContextId = context.Id;
        DatabaseContextName = context.Name;
        ApplicationName = context.ApplicationName;
        Environment = context.Environment;
        ContextConfigurationVersion = context.ConfigurationVersion;
        Operation = operation;
        RequesterId = requesterId;
        RequesterUserName = requesterUserName;
        SetReason(incidentReference, justification);
        Status = CorrectionStatus.Draft;
        PayloadHash = ComputePayloadHash();
    }

    public void SetReason(string incidentReference, string justification)
    {
        EnsureEditable();
        IncidentReference = Check.NotNullOrWhiteSpace(incidentReference, nameof(incidentReference), CorrectionConsts.MaxIncidentReferenceLength);
        Justification = Check.NotNullOrWhiteSpace(justification, nameof(justification), CorrectionConsts.MaxJustificationLength);
        OnPayloadChanged();
    }

    public void SetRecordTarget(AuthorizedTable table, string? recordKeyJson, IEnumerable<DataCorrectionDetail> details, string? concurrencyTokensJson = null)
    {
        EnsureEditable();
        if (Operation == CorrectionOperationType.ExecuteQuery)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionInvalidState);
        }

        if (table.DatabaseContextId != DatabaseContextId)
        {
            throw new BusinessException(SupportalErrorCodes.ContextMismatch);
        }

        AuthorizedTableId = table.Id;
        SchemaName = table.SchemaName;
        TableName = table.TableName;
        RecordKeyJson = Check.Length(recordKeyJson, nameof(recordKeyJson), CorrectionConsts.MaxRecordKeyLength);
        ConcurrencyTokensJson = Check.Length(concurrencyTokensJson, nameof(concurrencyTokensJson), CorrectionConsts.MaxRecordKeyLength);
        Details.Clear();
        foreach (var detail in details)
        {
            Details.Add(detail);
        }

        if (Operation != CorrectionOperationType.Delete && Details.Count == 0)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionNoChanges);
        }

        OnPayloadChanged();
    }

    public void SetQueryTarget(Guid queryId, int versionNumber, string? parametersJson)
    {
        EnsureEditable();
        if (Operation != CorrectionOperationType.ExecuteQuery)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionInvalidState);
        }

        PredefinedQueryId = queryId;
        QueryVersionNumber = versionNumber;
        QueryParametersJson = parametersJson;
        OnPayloadChanged();
    }

    /// <summary>Records the risk classification. Done by <c>DataCorrectionManager</c> on submit.</summary>
    internal void Submit(RiskLevel riskLevel, bool requiresApproval)
    {
        if (Status is not (CorrectionStatus.Draft or CorrectionStatus.Rejected))
        {
            throw InvalidState();
        }

        RiskLevel = riskLevel;
        RequiresApproval = requiresApproval;
        PayloadHash = ComputePayloadHash();
        Status = requiresApproval ? CorrectionStatus.PendingApproval : CorrectionStatus.Approved;
    }

    internal void Approve(Guid approverId, string? approverUserName, string? comment, DateTime now)
    {
        if (Status != CorrectionStatus.PendingApproval)
        {
            throw InvalidState();
        }

        if (approverId == RequesterId)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionSelfApproval);
        }

        EnsurePayloadIntact();
        Approvals.Add(new DataCorrectionApproval(Guid.NewGuid(), Id, approverId, approverUserName, ApprovalDecision.Approved, comment, PayloadHash, now));
        Status = CorrectionStatus.Approved;
    }

    internal void Reject(Guid approverId, string? approverUserName, string? comment, DateTime now)
    {
        if (Status != CorrectionStatus.PendingApproval)
        {
            throw InvalidState();
        }

        if (approverId == RequesterId)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionSelfApproval);
        }

        Approvals.Add(new DataCorrectionApproval(Guid.NewGuid(), Id, approverId, approverUserName, ApprovalDecision.Rejected, comment, PayloadHash, now));
        Status = CorrectionStatus.Rejected;
    }

    public void Cancel(Guid userId)
    {
        if (userId != RequesterId)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionNotOwner);
        }

        if (Status is CorrectionStatus.Executed or CorrectionStatus.Executing or CorrectionStatus.Cancelled)
        {
            throw InvalidState();
        }

        Status = CorrectionStatus.Cancelled;
    }

    /// <summary>
    /// Verifies the request is still exactly what was approved and moves it to Executing.
    /// Called inside the Supportal unit of work before touching the target database.
    /// </summary>
    internal void StartExecution(int currentContextConfigurationVersion, Guid executorId)
    {
        if (Status != CorrectionStatus.Approved)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionApprovalRequired);
        }

        EnsurePayloadIntact();

        if (RequiresApproval)
        {
            var approval = Approvals.LastOrDefault(a => a.Decision == ApprovalDecision.Approved);
            if (approval == null || approval.PayloadHash != PayloadHash)
            {
                throw new BusinessException(SupportalErrorCodes.CorrectionApprovalInvalidated);
            }
        }

        if (currentContextConfigurationVersion != ContextConfigurationVersion)
        {
            // The context was reconfigured (credentials, environment, limits...) after the request was prepared.
            InvalidateApprovals();
            Status = CorrectionStatus.Draft;
            throw new BusinessException(SupportalErrorCodes.ContextConfigurationChanged);
        }

        ExecutedByUserId = executorId;
        Status = CorrectionStatus.Executing;
    }

    internal void MarkExecuted(int affectedRows, DateTime now, string? correlationId)
    {
        Status = CorrectionStatus.Executed;
        AffectedRows = affectedRows;
        ExecutedTime = now;
        ExecutionError = null;
        CorrelationId = correlationId;
    }

    internal void MarkFailed(string error, DateTime now, string? correlationId)
    {
        Status = CorrectionStatus.Failed;
        ExecutedTime = now;
        ExecutionError = error.Length > CorrectionConsts.MaxErrorLength ? error[..CorrectionConsts.MaxErrorLength] : error;
        CorrelationId = correlationId;
    }

    /// <summary>Re-reads the current context version so a rejected/invalidated draft can be resubmitted.</summary>
    internal void RebindToContext(DatabaseContext context)
    {
        EnsureEditable();
        if (context.Id != DatabaseContextId)
        {
            throw new BusinessException(SupportalErrorCodes.ContextMismatch);
        }

        ContextConfigurationVersion = context.ConfigurationVersion;
        Environment = context.Environment;
        DatabaseContextName = context.Name;
        ApplicationName = context.ApplicationName;
        OnPayloadChanged();
    }

    public string ComputePayloadHash()
    {
        var sb = new StringBuilder();
        sb.Append("ctx=").Append(DatabaseContextId).Append('|');
        sb.Append("ver=").Append(ContextConfigurationVersion).Append('|');
        sb.Append("env=").Append((int)Environment).Append('|');
        sb.Append("op=").Append((int)Operation).Append('|');
        sb.Append("tbl=").Append(AuthorizedTableId).Append(':').Append(SchemaName).Append('.').Append(TableName).Append('|');
        sb.Append("key=").Append(RecordKeyJson).Append('|');
        sb.Append("tok=").Append(ConcurrencyTokensJson).Append('|');
        sb.Append("qry=").Append(PredefinedQueryId).Append(':').Append(QueryVersionNumber).Append(':').Append(QueryParametersJson).Append('|');
        sb.Append("inc=").Append(IncidentReference).Append('|');
        foreach (var detail in Details.OrderBy(d => d.ColumnName, StringComparer.OrdinalIgnoreCase))
        {
            sb.Append("col=").Append(detail.ColumnName)
                .Append(";old=").Append(detail.OldValue == null ? "\u2400" : Escape(detail.OldValue))
                .Append(";new=").Append(detail.NewValue == null ? "\u2400" : Escape(detail.NewValue))
                .Append('|');
        }

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(bytes);
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("|", "\\|").Replace(";", "\\;");

    private void EnsurePayloadIntact()
    {
        if (ComputePayloadHash() != PayloadHash)
        {
            InvalidateApprovals();
            throw new BusinessException(SupportalErrorCodes.CorrectionApprovalInvalidated);
        }
    }

    private void OnPayloadChanged()
    {
        var newHash = ComputePayloadHash();
        if (PayloadHash != null && newHash != PayloadHash && Status != CorrectionStatus.Draft)
        {
            InvalidateApprovals();
            Status = CorrectionStatus.Draft;
        }

        PayloadHash = newHash;
    }

    private void InvalidateApprovals()
    {
        foreach (var approval in Approvals.Where(a => a.Decision == ApprovalDecision.Approved))
        {
            approval.Invalidate();
        }
    }

    private void EnsureEditable()
    {
        if (Status is CorrectionStatus.Executing or CorrectionStatus.Executed or CorrectionStatus.Cancelled or CorrectionStatus.Failed)
        {
            throw InvalidState();
        }
    }

    private BusinessException InvalidState() =>
        new BusinessException(SupportalErrorCodes.CorrectionInvalidState).WithData("status", Status);
}
