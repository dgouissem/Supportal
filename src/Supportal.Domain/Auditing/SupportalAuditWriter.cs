using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.TargetDatabases;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;
using Volo.Abp.Tracing;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace Supportal.Auditing;

/// <summary>
/// Writes data-access and data-modification audit rows in their own unit of work, so the audit trail
/// survives even when the surrounding operation fails or is denied.
/// </summary>
public class SupportalAuditWriter : ITransientDependency
{
    private readonly IRepository<DatabaseAccessAuditLog, Guid> _accessRepository;
    private readonly IRepository<DataModificationAuditLog, Guid> _modificationRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ICurrentUser _currentUser;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IClock _clock;
    private readonly ICorrelationIdProvider _correlationIdProvider;

    public SupportalAuditWriter(
        IRepository<DatabaseAccessAuditLog, Guid> accessRepository,
        IRepository<DataModificationAuditLog, Guid> modificationRepository,
        IUnitOfWorkManager unitOfWorkManager,
        ICurrentUser currentUser,
        IGuidGenerator guidGenerator,
        IClock clock,
        ICorrelationIdProvider correlationIdProvider)
    {
        _accessRepository = accessRepository;
        _modificationRepository = modificationRepository;
        _unitOfWorkManager = unitOfWorkManager;
        _currentUser = currentUser;
        _guidGenerator = guidGenerator;
        _clock = clock;
        _correlationIdProvider = correlationIdProvider;
    }

    public string? CorrelationId => _correlationIdProvider.Get();

    public virtual async Task WriteAccessAsync(
        DataAccessType accessType,
        OperationOutcome outcome,
        Guid? contextId,
        string? contextName = null,
        string? applicationName = null,
        DatabaseEnvironment? environment = null,
        string? schemaName = null,
        string? tableName = null,
        string? recordKey = null,
        Guid? queryId = null,
        int? queryVersion = null,
        int? rowCount = null,
        string? details = null)
    {
        using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false);
        await _accessRepository.InsertAsync(new DatabaseAccessAuditLog(
            _guidGenerator.Create(), _clock.Now, _currentUser.Id, _currentUser.UserName,
            contextId, contextName, applicationName, environment, accessType, outcome,
            schemaName, tableName, recordKey, queryId, queryVersion, rowCount, details, CorrelationId));
        await uow.CompleteAsync();
    }

    public Task WriteAccessAsync(ResolvedDatabaseContext context, DataAccessType accessType, OperationOutcome outcome,
        string? schemaName = null, string? tableName = null, string? recordKey = null, Guid? queryId = null,
        int? queryVersion = null, int? rowCount = null, string? details = null)
    {
        return WriteAccessAsync(accessType, outcome, context.Id, context.Name, context.ApplicationName, context.Environment,
            schemaName, tableName, recordKey, queryId, queryVersion, rowCount, details);
    }

    public virtual async Task WriteModificationAsync(
        DataCorrectionRequest request,
        DatabaseProviderType providerType,
        OperationOutcome outcome,
        string? previousValuesJson,
        string? newValuesJson,
        int? affectedRows,
        string? error)
    {
        var approval = request.Approvals.LastOrDefault(a => a.Decision == ApprovalDecision.Approved);
        var approvalInfo = approval == null
            ? (request.RequiresApproval ? "approval missing" : $"no approval required (risk {request.RiskLevel})")
            : $"approved by {approval.ApproverUserName} ({approval.ApproverId}) at {approval.DecisionTime:o}";

        using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false);
        await _modificationRepository.InsertAsync(new DataModificationAuditLog(
            _guidGenerator.Create(), _clock.Now, _currentUser.Id, _currentUser.UserName,
            request.DatabaseContextId, request.DatabaseContextName, request.ApplicationName, request.Environment, providerType,
            request.SchemaName, request.TableName, request.RecordKeyJson, request.Operation,
            request.PredefinedQueryId, request.QueryVersionNumber, request.Id, request.IncidentReference,
            previousValuesJson, newValuesJson, approvalInfo, outcome, affectedRows, error, CorrelationId));
        await uow.CompleteAsync();
    }
}
