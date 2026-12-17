using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Volo.Abp.Domain.Entities.Auditing;

namespace Supportal.Corrections;

/// <summary>
/// Raises the minimum risk (and optionally lowers the affected-record cap) for an operation,
/// globally, per environment or per context. Policies can only make things stricter.
/// </summary>
public class OperationRiskPolicy : AuditedAggregateRoot<Guid>
{
    public Guid? DatabaseContextId { get; private set; }
    public DatabaseEnvironment? Environment { get; private set; }
    public CorrectionOperationType Operation { get; private set; }
    public RiskLevel MinimumRiskLevel { get; private set; }
    public int? MaxAffectedRecords { get; private set; }
    public bool IsEnabled { get; private set; }
    public string? Description { get; private set; }

    protected OperationRiskPolicy()
    {
    }

    public OperationRiskPolicy(Guid id, CorrectionOperationType operation, RiskLevel minimumRiskLevel, Guid? databaseContextId = null, DatabaseEnvironment? environment = null)
        : base(id)
    {
        Operation = operation;
        MinimumRiskLevel = minimumRiskLevel;
        DatabaseContextId = databaseContextId;
        Environment = environment;
        IsEnabled = true;
    }

    public void Update(RiskLevel minimumRiskLevel, int? maxAffectedRecords, bool isEnabled, string? description)
    {
        MinimumRiskLevel = minimumRiskLevel;
        MaxAffectedRecords = maxAffectedRecords is > 0 ? maxAffectedRecords : null;
        IsEnabled = isEnabled;
        Description = description?.Length > 1024 ? description[..1024] : description;
    }

    public bool AppliesTo(Guid contextId, DatabaseEnvironment environment, CorrectionOperationType operation) =>
        IsEnabled
        && Operation == operation
        && (DatabaseContextId == null || DatabaseContextId == contextId)
        && (Environment == null || Environment == environment);
}
