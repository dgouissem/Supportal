using Supportal.Auditing;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Queries;
using Volo.Abp.Application.Services;

namespace Supportal.Dashboard;

public class DashboardFilterDto
{
    public string? ApplicationName { get; set; }
    public Guid? DatabaseContextId { get; set; }
    public DatabaseEnvironment? Environment { get; set; }
}

public class DashboardDto
{
    public int TotalContexts { get; set; }
    public int AvailableContexts { get; set; }
    public int UnavailableContexts { get; set; }
    public int AuthorizedTables { get; set; }
    public int PredefinedQueries { get; set; }
    public int PendingApprovals { get; set; }
    public int FailedOperationsLast7Days { get; set; }
    public bool EmergencyReadOnly { get; set; }
    public bool WritesEnabled { get; set; }
    public List<QueryExecutionLogDto> RecentExecutions { get; set; } = new();
    public List<DataModificationAuditLogDto> RecentModifications { get; set; } = new();
    public List<DataCorrectionRequestDto> PendingApprovalItems { get; set; } = new();
    public List<string> Applications { get; set; } = new();
}

public interface IDashboardAppService : IApplicationService
{
    Task<DashboardDto> GetAsync(DashboardFilterDto input);
}
