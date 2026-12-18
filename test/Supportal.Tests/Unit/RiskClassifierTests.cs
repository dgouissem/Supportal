using Shouldly;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Xunit;

namespace Supportal.Unit;

public class RiskClassifierTests
{
    private static DatabaseContext Context(DatabaseEnvironment environment) =>
        new(Guid.NewGuid(), "CTX", "Ctx", "App", environment, DatabaseProviderType.SqlServer, "srv", "db");

    [Fact]
    public void Low_risk_in_development_runs_without_confirmation()
    {
        var result = RiskClassifier.Classify(Context(DatabaseEnvironment.Development), CorrectionOperationType.Update, RiskLevel.Low, false, 1, 100, Array.Empty<OperationRiskPolicy>());
        result.RiskLevel.ShouldBe(RiskLevel.Low);
        result.RequiresConfirmation.ShouldBeFalse();
        result.RequiresApproval.ShouldBeFalse();
    }

    [Fact]
    public void Production_update_needs_confirmation_and_delete_needs_approval()
    {
        var production = Context(DatabaseEnvironment.Production);
        var update = RiskClassifier.Classify(production, CorrectionOperationType.Update, RiskLevel.Low, false, 1, 100, Array.Empty<OperationRiskPolicy>());
        update.RiskLevel.ShouldBe(RiskLevel.Medium);
        update.RequiresConfirmation.ShouldBeTrue();
        update.RequiresApproval.ShouldBeFalse();

        var delete = RiskClassifier.Classify(production, CorrectionOperationType.Delete, RiskLevel.Low, false, 1, 100, Array.Empty<OperationRiskPolicy>());
        delete.RiskLevel.ShouldBe(RiskLevel.High);
        delete.RequiresApproval.ShouldBeTrue();
    }

    [Fact]
    public void Policies_only_raise_risk_and_lower_limits()
    {
        var context = Context(DatabaseEnvironment.Staging);
        var policies = new[]
        {
            new OperationRiskPolicy(Guid.NewGuid(), CorrectionOperationType.Update, RiskLevel.High, environment: DatabaseEnvironment.Staging),
            new OperationRiskPolicy(Guid.NewGuid(), CorrectionOperationType.Update, RiskLevel.Low, databaseContextId: context.Id)
        };
        policies[1].Update(RiskLevel.Low, 1, true, null);

        var result = RiskClassifier.Classify(context, CorrectionOperationType.Update, RiskLevel.Medium, false, 50, 100, policies);
        result.RiskLevel.ShouldBe(RiskLevel.High);
        result.MaxAffectedRecords.ShouldBe(1);
    }

    [Fact]
    public void Always_approve_flag_forces_high_risk()
    {
        var result = RiskClassifier.Classify(Context(DatabaseEnvironment.Development), CorrectionOperationType.Create, RiskLevel.Low, true, 1, 100, Array.Empty<OperationRiskPolicy>());
        result.RequiresApproval.ShouldBeTrue();
    }
}
