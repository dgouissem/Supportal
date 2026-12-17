using Microsoft.AspNetCore.Mvc;
using Supportal.DatabaseContexts;
using Volo.Abp;
using Volo.Abp.Application.Dtos;

namespace Supportal.Controllers;

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/database-contexts")]
public class DatabaseContextController : SupportalController, IDatabaseContextAppService
{
    private readonly IDatabaseContextAppService _service;
    public DatabaseContextController(IDatabaseContextAppService service) => _service = service;

    [HttpGet] public Task<PagedResultDto<DatabaseContextDto>> GetListAsync([FromQuery] GetDatabaseContextsInput input) => _service.GetListAsync(input);
    [HttpGet("{id}")] public Task<DatabaseContextDto> GetAsync(Guid id) => _service.GetAsync(id);
    [HttpPost] public Task<DatabaseContextDto> CreateAsync(CreateUpdateDatabaseContextDto input) => _service.CreateAsync(input);
    [HttpPut("{id}")] public Task<DatabaseContextDto> UpdateAsync(Guid id, CreateUpdateDatabaseContextDto input) => _service.UpdateAsync(id, input);
    [HttpDelete("{id}")] public Task DeleteAsync(Guid id) => _service.DeleteAsync(id);
    [HttpPost("{id}/activate")] public Task<DatabaseContextDto> ActivateAsync(Guid id, ChangeContextStateInput input) => _service.ActivateAsync(id, input);
    [HttpPost("{id}/deactivate")] public Task<DatabaseContextDto> DeactivateAsync(Guid id, ChangeContextStateInput input) => _service.DeactivateAsync(id, input);
    [HttpPost("{id}/archive")] public Task<DatabaseContextDto> ArchiveAsync(Guid id, ChangeContextStateInput input) => _service.ArchiveAsync(id, input);
    [HttpPost("{id}/disable-writes")] public Task<DatabaseContextDto> DisableWritesAsync(Guid id, ChangeContextStateInput input) => _service.DisableWritesAsync(id, input);
    [HttpPost("{id}/enable-writes")] public Task<DatabaseContextDto> EnableWritesAsync(Guid id, ChangeContextStateInput input) => _service.EnableWritesAsync(id, input);
    [HttpPost("{id}/test-connection")] public Task<ConnectionTestResultDto> TestConnectionAsync(Guid id) => _service.TestConnectionAsync(id);
    [HttpGet("{id}/history")] public Task<ListResultDto<DatabaseContextHistoryDto>> GetHistoryAsync(Guid id) => _service.GetHistoryAsync(id);
    [HttpGet("{id}/permissions")] public Task<ListResultDto<DatabaseContextPermissionDto>> GetPermissionsAsync(Guid id) => _service.GetPermissionsAsync(id);
    [HttpPut("{id}/permissions")] public Task<DatabaseContextPermissionDto> SetPermissionAsync(Guid id, SetDatabaseContextPermissionDto input) => _service.SetPermissionAsync(id, input);
    [HttpDelete("{id}/permissions/{permissionId}")] public Task DeletePermissionAsync(Guid id, Guid permissionId) => _service.DeletePermissionAsync(id, permissionId);
}

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/context-selection")]
public class ContextSelectionController : SupportalController, IContextSelectionAppService
{
    private readonly IContextSelectionAppService _service;
    public ContextSelectionController(IContextSelectionAppService service) => _service = service;

    [HttpGet] public Task<ListResultDto<SelectableDatabaseContextDto>> GetAvailableAsync() => _service.GetAvailableAsync();
    [HttpPost("{id}")] public Task<SelectableDatabaseContextDto> SelectAsync(Guid id) => _service.SelectAsync(id);
}

[RemoteService(Name = "Supportal")]
[Area("supportal")]
[Route("api/supportal/database-providers")]
public class DatabaseProviderController : SupportalController, IDatabaseProviderAppService
{
    private readonly IDatabaseProviderAppService _service;
    public DatabaseProviderController(IDatabaseProviderAppService service) => _service = service;

    [HttpGet] public Task<ListResultDto<DatabaseProviderConfigurationDto>> GetListAsync() => _service.GetListAsync();
    [HttpPut("{providerType}")] public Task<DatabaseProviderConfigurationDto> UpdateAsync(DatabaseProviderType providerType, UpdateDatabaseProviderConfigurationDto input) => _service.UpdateAsync(providerType, input);
}
