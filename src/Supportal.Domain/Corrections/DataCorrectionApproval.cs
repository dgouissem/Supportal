using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace Supportal.Corrections;

/// <summary>An approval decision bound to the exact payload hash it was given for.</summary>
public class DataCorrectionApproval : Entity<Guid>
{
    public Guid DataCorrectionRequestId { get; private set; }
    public Guid ApproverId { get; private set; }
    public string? ApproverUserName { get; private set; }
    public ApprovalDecision Decision { get; private set; }
    public string? Comment { get; private set; }
    public string PayloadHash { get; private set; } = default!;
    public DateTime DecisionTime { get; private set; }

    protected DataCorrectionApproval()
    {
    }

    internal DataCorrectionApproval(Guid id, Guid requestId, Guid approverId, string? approverUserName, ApprovalDecision decision, string? comment, string payloadHash, DateTime decisionTime)
        : base(id)
    {
        DataCorrectionRequestId = requestId;
        ApproverId = approverId;
        ApproverUserName = approverUserName;
        Decision = decision;
        Comment = Check.Length(comment, nameof(comment), CorrectionConsts.MaxCommentLength);
        PayloadHash = payloadHash;
        DecisionTime = decisionTime;
    }

    internal void Invalidate() => Decision = ApprovalDecision.Invalidated;
}
