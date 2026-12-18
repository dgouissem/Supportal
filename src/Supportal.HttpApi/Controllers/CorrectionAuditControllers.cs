using Microsoft.AspNetCore.Mvc;
using Supportal.Auditing;
using Supportal.Corrections;
using Supportal.Dashboard;
using Supportal.Safety;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Uow;

namespace Supportal.Controllers;

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/corrections")]
public class DataCorrectionController : SupportalController, IDataCorrectionAppService
{
    private readonly IDataCorrectionAppService _service;
    public DataCorrectionController(IDataCorrectionAppService service) => _service = service;

    [HttpPost("contexts/{contextId}/prepare-record-change")] public Task<CorrectionPreviewDto> PrepareRecordChangeAsync(Guid contextId, PrepareRecordChangeInput input) => _service.PrepareRecordChangeAsync(contextId, input);
    [HttpPost("contexts/{contextId}/prepare-query-execution")] public Task<CorrectionPreviewDto> PrepareQueryExecutionAsync(Guid contextId, PrepareQueryExecutionInput input) => _service.PrepareQueryExecutionAsync(contextId, input);
    // Execution commits in steps (mark executing, write the target, record the outcome); an outer request
    // transaction would hide those steps from each other, so these two actions run without one.
    [HttpPost("{id}/submit"), UnitOfWork(isTransactional: false)] public Task<DataCorrectionRequestDto> SubmitAsync(Guid id, SubmitCorrectionInput input) => _service.SubmitAsync(id, input);
    [HttpPost("{id}/execute"), UnitOfWork(isTransactional: false)] public Task<DataCorrectionRequestDto> ExecuteAsync(Guid id, ExecuteCorrectionInput input) => _service.ExecuteAsync(id, input);
    [HttpPost("{id}/cancel")] public Task<DataCorrectionRequestDto> CancelAsync(Guid id) => _service.CancelAsync(id);
    [HttpGet("{id}")] public Task<DataCorrectionRequestDto> GetAsync(Guid id) => _service.GetAsync(id);
    [HttpGet] public Task<PagedResultDto<DataCorrectionRequestDto>> GetListAsync([FromQuery] GetCorrectionsInput input) => _service.GetListAsync(input);
}

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/approvals")]
public class ApprovalController : SupportalController, IApprovalAppService
{
    private readonly IApprovalAppService _service;
    public ApprovalController(IApprovalAppService service) => _service = service;

    [HttpGet("pending")] public Task<PagedResultDto<DataCorrectionRequestDto>> GetPendingListAsync([FromQuery] GetCorrectionsInput input) => _service.GetPendingListAsync(input);
    [HttpPost("{id}/approve")] public Task<DataCorrectionRequestDto> ApproveAsync(Guid id, ReviewCorrectionInput input) => _service.ApproveAsync(id, input);
    [HttpPost("{id}/reject")] public Task<DataCorrectionRequestDto> RejectAsync(Guid id, ReviewCorrectionInput input) => _service.RejectAsync(id, input);
    [HttpGet("history")] public Task<PagedResultDto<DataCorrectionRequestDto>> GetHistoryAsync([FromQuery] GetCorrectionsInput input) => _service.GetHistoryAsync(input);
}

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/audit")]
public class SupportalAuditLogController : SupportalController, ISupportalAuditLogAppService
{
    private readonly ISupportalAuditLogAppService _service;
    public SupportalAuditLogController(ISupportalAuditLogAppService service) => _service = service;

    [HttpGet("modifications")] public Task<PagedResultDto<DataModificationAuditLogDto>> GetModificationLogsAsync([FromQuery] GetAuditLogsInput input) => _service.GetModificationLogsAsync(input);
    [HttpGet("access")] public Task<PagedResultDto<DatabaseAccessAuditLogDto>> GetAccessLogsAsync([FromQuery] GetAuditLogsInput input) => _service.GetAccessLogsAsync(input);
}

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/dashboard")]
public class DashboardController : SupportalController, IDashboardAppService
{
    private readonly IDashboardAppService _service;
    public DashboardController(IDashboardAppService service) => _service = service;

    [HttpGet] public Task<DashboardDto> GetAsync([FromQuery] DashboardFilterDto input) => _service.GetAsync(input);
}

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/safety")]
public class SafetyController : SupportalController, ISafetyAppService
{
    private readonly ISafetyAppService _service;
    public SafetyController(ISafetyAppService service) => _service = service;

    [HttpGet] public Task<SafetySettingsDto> GetAsync() => _service.GetAsync();
    [HttpPut] public Task<SafetySettingsDto> UpdateAsync(SafetySettingsDto input) => _service.UpdateAsync(input);
}

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/risk-policies")]
public class RiskPolicyController : SupportalController, IRiskPolicyAppService
{
    private readonly IRiskPolicyAppService _service;
    public RiskPolicyController(IRiskPolicyAppService service) => _service = service;

    [HttpGet] public Task<ListResultDto<OperationRiskPolicyDto>> GetListAsync() => _service.GetListAsync();
    [HttpPost] public Task<OperationRiskPolicyDto> CreateAsync(CreateUpdateOperationRiskPolicyDto input) => _service.CreateAsync(input);
    [HttpPut("{id}")] public Task<OperationRiskPolicyDto> UpdateAsync(Guid id, CreateUpdateOperationRiskPolicyDto input) => _service.UpdateAsync(id, input);
    [HttpDelete("{id}")] public Task DeleteAsync(Guid id) => _service.DeleteAsync(id);
}
