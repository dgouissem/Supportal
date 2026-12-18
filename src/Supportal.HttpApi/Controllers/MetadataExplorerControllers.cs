using Microsoft.AspNetCore.Mvc;
using Supportal.DataExplorer;
using Supportal.Metadata;
using Volo.Abp;
using Volo.Abp.Application.Dtos;

namespace Supportal.Controllers;

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/database-contexts/{contextId}/metadata")]
public class MetadataController : SupportalController, IMetadataAppService
{
    private readonly IMetadataAppService _service;
    public MetadataController(IMetadataAppService service) => _service = service;

    [HttpGet("discover/schemas")] public Task<ListResultDto<string>> DiscoverSchemasAsync(Guid contextId) => _service.DiscoverSchemasAsync(contextId);
    [HttpGet("discover/objects")] public Task<ListResultDto<DiscoveredObjectDto>> DiscoverObjectsAsync(Guid contextId, [FromQuery] string? schemaName) => _service.DiscoverObjectsAsync(contextId, schemaName);
    [HttpGet("schemas")] public Task<ListResultDto<AuthorizedSchemaDto>> GetSchemasAsync(Guid contextId) => _service.GetSchemasAsync(contextId);
    [HttpPost("schemas")] public Task<AuthorizedSchemaDto> CreateSchemaAsync(Guid contextId, CreateAuthorizedSchemaDto input) => _service.CreateSchemaAsync(contextId, input);
    [HttpPut("schemas/{schemaId}")] public Task<AuthorizedSchemaDto> UpdateSchemaAsync(Guid contextId, Guid schemaId, UpdateAuthorizedSchemaDto input) => _service.UpdateSchemaAsync(contextId, schemaId, input);
    [HttpGet("tables")] public Task<ListResultDto<AuthorizedTableDto>> GetTablesAsync(Guid contextId) => _service.GetTablesAsync(contextId);
    [HttpGet("tables/{tableId}")] public Task<AuthorizedTableDto> GetTableAsync(Guid contextId, Guid tableId) => _service.GetTableAsync(contextId, tableId);
    [HttpPost("tables/import")] public Task<AuthorizedTableDto> ImportTableAsync(Guid contextId, ImportTableInput input) => _service.ImportTableAsync(contextId, input);
    [HttpPost("tables/{tableId}/refresh")] public Task<AuthorizedTableDto> RefreshTableAsync(Guid contextId, Guid tableId) => _service.RefreshTableAsync(contextId, tableId);
    [HttpPut("tables/{tableId}")] public Task<AuthorizedTableDto> UpdateTableAsync(Guid contextId, Guid tableId, UpdateAuthorizedTableDto input) => _service.UpdateTableAsync(contextId, tableId, input);
    [HttpPut("tables/{tableId}/columns")] public Task<AuthorizedTableDto> UpdateColumnsAsync(Guid contextId, Guid tableId, List<UpdateAuthorizedColumnDto> input) => _service.UpdateColumnsAsync(contextId, tableId, input);
    [HttpPut("tables/{tableId}/operation-permissions")] public Task<AuthorizedTableDto> SetOperationPermissionAsync(Guid contextId, Guid tableId, SetTableOperationPermissionDto input) => _service.SetOperationPermissionAsync(contextId, tableId, input);
    [HttpDelete("tables/{tableId}")] public Task DeleteTableAsync(Guid contextId, Guid tableId) => _service.DeleteTableAsync(contextId, tableId);
}

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/database-contexts/{contextId}/explorer")]
public class DataExplorerController : SupportalController, IDataExplorerAppService
{
    private readonly IDataExplorerAppService _service;
    public DataExplorerController(IDataExplorerAppService service) => _service = service;

    [HttpGet("navigation")] public Task<ListResultDto<ExplorerSchemaDto>> GetNavigationAsync(Guid contextId) => _service.GetNavigationAsync(contextId);
    [HttpGet("tables/{tableId}")] public Task<ExplorerTableMetadataDto> GetTableMetadataAsync(Guid contextId, Guid tableId) => _service.GetTableMetadataAsync(contextId, tableId);

    // POST so filters and search text stay out of URLs and proxy logs.
    [HttpPost("tables/{tableId}/records/search")] public Task<RecordPageDto> GetRecordsAsync(Guid contextId, Guid tableId, GetRecordsInput input) => _service.GetRecordsAsync(contextId, tableId, input);
    [HttpPost("tables/{tableId}/records/get")] public Task<RecordDto> GetRecordAsync(Guid contextId, Guid tableId, GetRecordInput input) => _service.GetRecordAsync(contextId, tableId, input);
}
