using Microsoft.AspNetCore.Mvc;
using Supportal.Queries;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Content;

namespace Supportal.Controllers;

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/query-management")]
public class QueryManagementController : SupportalController, IQueryManagementAppService
{
    private readonly IQueryManagementAppService _service;
    public QueryManagementController(IQueryManagementAppService service) => _service = service;

    [HttpGet("contexts/{contextId}")] public Task<ListResultDto<PredefinedQueryDto>> GetListAsync(Guid contextId) => _service.GetListAsync(contextId);
    [HttpGet("contexts/{contextId}/{id}")] public Task<PredefinedQueryDto> GetAsync(Guid contextId, Guid id) => _service.GetAsync(contextId, id);
    [HttpPost("contexts/{contextId}")] public Task<PredefinedQueryDto> CreateAsync(Guid contextId, CreatePredefinedQueryDto input) => _service.CreateAsync(contextId, input);
    [HttpPut("contexts/{contextId}/{id}")] public Task<PredefinedQueryDto> UpdateAsync(Guid contextId, Guid id, UpdatePredefinedQueryDto input) => _service.UpdateAsync(contextId, id, input);
    [HttpPost("contexts/{contextId}/{id}/versions")] public Task<PredefinedQueryDto> AddVersionAsync(Guid contextId, Guid id, CreateQueryVersionDto input) => _service.AddVersionAsync(contextId, id, input);
    [HttpPost("contexts/{contextId}/{id}/versions/{versionNumber}/submit")] public Task<PredefinedQueryDto> SubmitVersionAsync(Guid contextId, Guid id, int versionNumber) => _service.SubmitVersionAsync(contextId, id, versionNumber);
    [HttpPost("contexts/{contextId}/{id}/versions/{versionNumber}/approve")] public Task<PredefinedQueryDto> ApproveVersionAsync(Guid contextId, Guid id, int versionNumber, ReviewQueryVersionDto input) => _service.ApproveVersionAsync(contextId, id, versionNumber, input);
    [HttpPost("contexts/{contextId}/{id}/versions/{versionNumber}/reject")] public Task<PredefinedQueryDto> RejectVersionAsync(Guid contextId, Guid id, int versionNumber, ReviewQueryVersionDto input) => _service.RejectVersionAsync(contextId, id, versionNumber, input);
    [HttpPost("contexts/{contextId}/{id}/activate")] public Task<PredefinedQueryDto> ActivateAsync(Guid contextId, Guid id) => _service.ActivateAsync(contextId, id);
    [HttpPost("contexts/{contextId}/{id}/deactivate")] public Task<PredefinedQueryDto> DeactivateAsync(Guid contextId, Guid id) => _service.DeactivateAsync(contextId, id);
    [HttpGet("pending-versions")] public Task<ListResultDto<PendingQueryVersionDto>> GetPendingVersionsAsync() => _service.GetPendingVersionsAsync();
}

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/database-contexts/{contextId}/queries")]
public class QueryCatalogController : SupportalController, IQueryCatalogAppService
{
    private readonly IQueryCatalogAppService _service;
    public QueryCatalogController(IQueryCatalogAppService service) => _service = service;

    [HttpGet] public Task<ListResultDto<CatalogQueryDto>> GetListAsync(Guid contextId, [FromQuery] GetQueriesInput input) => _service.GetListAsync(contextId, input);
    [HttpGet("{queryId}")] public Task<CatalogQueryDto> GetAsync(Guid contextId, Guid queryId) => _service.GetAsync(contextId, queryId);
    [HttpPost("{queryId}/execute")] public Task<QueryResultDto> ExecuteAsync(Guid contextId, Guid queryId, ExecuteQueryInput input) => _service.ExecuteAsync(contextId, queryId, input);
    [HttpPost("{queryId}/export")] public Task<IRemoteStreamContent> ExportAsync(Guid contextId, Guid queryId, ExecuteQueryInput input) => _service.ExportAsync(contextId, queryId, input);
    [HttpGet("executions")] public Task<PagedResultDto<QueryExecutionLogDto>> GetExecutionsAsync(Guid contextId, [FromQuery] GetQueryExecutionsInput input) => _service.GetExecutionsAsync(contextId, input);
}
