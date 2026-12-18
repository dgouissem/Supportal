using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace Supportal.Corrections;

public sealed record RiskAssessment(RiskLevel RiskLevel, bool RequiresConfirmation, bool RequiresApproval, int MaxAffectedRecords);

/// <summary>
/// Computes the risk of a write. Rules only ever raise risk:
/// table/query risk, production baseline (writes ≥ Medium, deletes and modification queries = High),
/// explicit "always approve" flag, and matching <see cref="OperationRiskPolicy"/> rows.
/// Low = run immediately, Medium = explicit confirmation, High = approval by another user.
/// </summary>
public class RiskClassifier : DomainService
{
    private readonly IRepository<OperationRiskPolicy, Guid> _policyRepository;

    public RiskClassifier(IRepository<OperationRiskPolicy, Guid> policyRepository)
    {
        _policyRepository = policyRepository;
    }

    public virtual async Task<RiskAssessment> ClassifyAsync(
        DatabaseContext context,
        CorrectionOperationType operation,
        RiskLevel baseRisk,
        bool alwaysRequireApproval,
        int objectMaxAffectedRecords,
        int globalMaxAffectedRecords)
    {
        var policies = await _policyRepository.GetListAsync(p => p.IsEnabled && p.Operation == operation);
        return Classify(context, operation, baseRisk, alwaysRequireApproval, objectMaxAffectedRecords, globalMaxAffectedRecords, policies);
    }

    public static RiskAssessment Classify(
        DatabaseContext context,
        CorrectionOperationType operation,
        RiskLevel baseRisk,
        bool alwaysRequireApproval,
        int objectMaxAffectedRecords,
        int globalMaxAffectedRecords,
        IEnumerable<OperationRiskPolicy> policies)
    {
        var risk = baseRisk;

        // A delete can't be undone from Supportal, so it always needs an explicit confirmation.
        if (operation == CorrectionOperationType.Delete)
        {
            risk = Max(risk, RiskLevel.Medium);
        }

        if (context.IsProduction)
        {
            risk = Max(risk, operation is CorrectionOperationType.Delete or CorrectionOperationType.ExecuteQuery
                ? RiskLevel.High
                : RiskLevel.Medium);
        }

        if (alwaysRequireApproval)
        {
            risk = RiskLevel.High;
        }

        var maxAffected = Math.Min(Math.Min(objectMaxAffectedRecords, context.MaxAffectedRecords), globalMaxAffectedRecords);
        foreach (var policy in policies.Where(p => p.AppliesTo(context.Id, context.Environment, operation)))
        {
            risk = Max(risk, policy.MinimumRiskLevel);
            if (policy.MaxAffectedRecords.HasValue)
            {
                maxAffected = Math.Min(maxAffected, policy.MaxAffectedRecords.Value);
            }
        }

        return new RiskAssessment(
            risk,
            RequiresConfirmation: risk >= RiskLevel.Medium || context.IsProduction,
            RequiresApproval: risk == RiskLevel.High,
            MaxAffectedRecords: Math.Max(1, maxAffected));
    }

    private static RiskLevel Max(RiskLevel a, RiskLevel b) => a >= b ? a : b;
}
