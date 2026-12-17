using Microsoft.AspNetCore.Authorization;
using Supportal.Auditing;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.Permissions;
using Supportal.Queries;
using Supportal.Safety;
using Supportal.TargetDatabases;
using Volo.Abp.Domain.Repositories;

namespace Supportal.Dashboard;

[Authorize(SupportalPermissions.Dashboard)]
public class DashboardAppService : SupportalAppService, IDashboardAppService
{
    private readonly IRepository<DatabaseContext, Guid> _contextRepository;
    private readonly IRepository<AuthorizedTable, Guid> _tableRepository;
    private readonly IRepository<PredefinedQuery, Guid> _queryRepository;
    private readonly IRepository<QueryExecutionLog, Guid> _executionRepository;
    private readonly IRepository<DataModificationAuditLog, Guid> _modificationRepository;
    private readonly IRepository<DataCorrectionRequest, Guid> _correctionRepository;
    private readonly IDatabasePermissionValidator _permissionValidator;
    private readonly WriteSafetyChecker _safetyChecker;

    public DashboardAppService(
        IRepository<DatabaseContext, Guid> contextRepository,
        IRepository<AuthorizedTable, Guid> tableRepository,
        IRepository<PredefinedQuery, Guid> queryRepository,
        IRepository<QueryExecutionLog, Guid> executionRepository,
        IRepository<DataModificationAuditLog, Guid> modificationRepository,
        IRepository<DataCorrectionRequest, Guid> correctionRepository,
        IDatabasePermissionValidator permissionValidator,
        WriteSafetyChecker safetyChecker)
    {
        _contextRepository = contextRepository;
        _tableRepository = tableRepository;
        _queryRepository = queryRepository;
        _executionRepository = executionRepository;
        _modificationRepository = modificationRepository;
        _correctionRepository = correctionRepository;
        _permissionValidator = permissionValidator;
        _safetyChecker = safetyChecker;
    }

    public virtual async Task<DashboardDto> GetAsync(DashboardFilterDto input)
    {
        // Administrators see every context; others see only contexts they were granted.
        var seeAll = await AuthorizationService.IsGrantedAsync(SupportalPermissions.DatabaseContexts.Manage);
        var accessible = seeAll ? null : await _permissionValidator.GetAccessibleContextIdsAsync();

        var contexts = (await _contextRepository.GetListAsync(c => c.Status != DatabaseContextStatus.Archived))
            .Where(c => accessible == null || accessible.Contains(c.Id))
            .Where(c => input.ApplicationName == null || c.ApplicationName == input.ApplicationName)
            .Where(c => input.Environment == null || c.Environment == input.Environment)
            .Where(c => input.DatabaseContextId == null || c.Id == input.DatabaseContextId)
            .ToList();
        var ids = contexts.Select(c => c.Id).ToList();
        var weekAgo = Clock.Now.AddDays(-7);
        var userId = CurrentUser.Id;

        var recentExecutions = await AsyncExecuter.ToListAsync((await _executionRepository.GetQueryableAsync())
            .Where(e => ids.Contains(e.DatabaseContextId)).OrderByDescending(e => e.CreationTime).Take(10));
        var recentModifications = await AsyncExecuter.ToListAsync((await _modificationRepository.GetQueryableAsync())
            .Where(e => ids.Contains(e.DatabaseContextId)).OrderByDescending(e => e.CreationTime).Take(10));
        var pending = await AsyncExecuter.ToListAsync((await _correctionRepository.WithDetailsAsync())
            .Where(r => ids.Contains(r.DatabaseContextId) && r.Status == CorrectionStatus.PendingApproval && r.RequesterId != userId)
            .OrderBy(r => r.CreationTime).Take(10));

        var failedModifications = await AsyncExecuter.CountAsync((await _modificationRepository.GetQueryableAsync())
            .Where(e => ids.Contains(e.DatabaseContextId) && e.Outcome != OperationOutcome.Succeeded && e.CreationTime >= weekAgo));
        var failedExecutions = await AsyncExecuter.CountAsync((await _executionRepository.GetQueryableAsync())
            .Where(e => ids.Contains(e.DatabaseContextId) && e.Status == QueryExecutionStatus.Failed && e.CreationTime >= weekAgo));

        return new DashboardDto
        {
            TotalContexts = contexts.Count,
            AvailableContexts = contexts.Count(c => c.Status == DatabaseContextStatus.Active && c.Availability == DatabaseAvailabilityStatus.Available),
            UnavailableContexts = contexts.Count(c => c.Status == DatabaseContextStatus.Active && c.Availability is DatabaseAvailabilityStatus.Unavailable or DatabaseAvailabilityStatus.Degraded),
            AuthorizedTables = await _tableRepository.CountAsync(t => ids.Contains(t.DatabaseContextId) && t.IsEnabled),
            PredefinedQueries = await _queryRepository.CountAsync(q => ids.Contains(q.DatabaseContextId) && q.IsActive),
            PendingApprovals = await _correctionRepository.CountAsync(r => ids.Contains(r.DatabaseContextId) && r.Status == CorrectionStatus.PendingApproval),
            FailedOperationsLast7Days = failedModifications + failedExecutions,
            EmergencyReadOnly = await _safetyChecker.IsEmergencyReadOnlyAsync(),
            WritesEnabled = await _safetyChecker.AreWritesEnabledAsync(),
            RecentExecutions = recentExecutions.Select(e => e.ToDto()).ToList(),
            RecentModifications = recentModifications.Select(e => e.ToDto()).ToList(),
            PendingApprovalItems = pending.Select(p => p.ToDto(canViewSensitive: false)).ToList(),
            Applications = contexts.Select(c => c.ApplicationName).Distinct().OrderBy(a => a).ToList()
        };
    }
}
