using Supportal.Metadata;

namespace Supportal.TargetDatabases;

public enum ContextCapability
{
    Select = 0,
    Browse = 1,
    ExecuteQueries = 2,
    Export = 3,
    Create = 4,
    Update = 5,
    Delete = 6,
    Approve = 7,
    ViewSensitive = 8
}

/// <summary>Effective rights of the current user on one context (union of user and role grants).</summary>
public sealed class ContextAccess
{
    public Guid ContextId { get; init; }
    public bool HasAccess { get; init; }
    public TableOperations Operations { get; init; }
    public bool CanExecuteQueries { get; init; }
    public bool CanExport { get; init; }
    public bool CanApprove { get; init; }
    public bool CanViewSensitive { get; init; }
    public Guid? UserId { get; init; }
    public IReadOnlyList<string> Roles { get; init; } = Array.Empty<string>();

    public static ContextAccess None(Guid contextId) => new() { ContextId = contextId, HasAccess = false };

    public bool Allows(RecordOperation operation) => HasAccess && (Operations & operation.ToFlag()) != 0;
}
