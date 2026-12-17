namespace Supportal.Corrections;

public enum CorrectionOperationType
{
    Create = 0,
    Update = 1,
    Delete = 2,

    /// <summary>Runs an approved modification query from the Query Catalog.</summary>
    ExecuteQuery = 3
}

public enum CorrectionStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Rejected = 3,
    Executing = 4,
    Executed = 5,
    Failed = 6,
    Cancelled = 7
}

public enum ApprovalDecision
{
    Approved = 0,
    Rejected = 1,
    Invalidated = 2
}
