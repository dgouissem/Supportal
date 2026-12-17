using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Supportal.DatabaseContexts;

public interface IDatabaseContextAppService : IApplicationService
{
    Task<PagedResultDto<DatabaseContextDto>> GetListAsync(GetDatabaseContextsInput input);
    Task<DatabaseContextDto> GetAsync(Guid id);
    Task<DatabaseContextDto> CreateAsync(CreateUpdateDatabaseContextDto input);
    Task<DatabaseContextDto> UpdateAsync(Guid id, CreateUpdateDatabaseContextDto input);
    Task DeleteAsync(Guid id);
    Task<DatabaseContextDto> ActivateAsync(Guid id, ChangeContextStateInput input);
    Task<DatabaseContextDto> DeactivateAsync(Guid id, ChangeContextStateInput input);
    Task<DatabaseContextDto> ArchiveAsync(Guid id, ChangeContextStateInput input);
    Task<DatabaseContextDto> DisableWritesAsync(Guid id, ChangeContextStateInput input);
    Task<DatabaseContextDto> EnableWritesAsync(Guid id, ChangeContextStateInput input);
    Task<ConnectionTestResultDto> TestConnectionAsync(Guid id);
    Task<ListResultDto<DatabaseContextHistoryDto>> GetHistoryAsync(Guid id);
    Task<ListResultDto<DatabaseContextPermissionDto>> GetPermissionsAsync(Guid id);
    Task<DatabaseContextPermissionDto> SetPermissionAsync(Guid id, SetDatabaseContextPermissionDto input);
    Task DeletePermissionAsync(Guid id, Guid permissionId);
}

/// <summary>Context selection for support engineers. Every other service re-validates the context on each call.</summary>
public interface IContextSelectionAppService : IApplicationService
{
    Task<ListResultDto<SelectableDatabaseContextDto>> GetAvailableAsync();
    Task<SelectableDatabaseContextDto> SelectAsync(Guid id);
}

public interface IDatabaseProviderAppService : IApplicationService
{
    Task<ListResultDto<DatabaseProviderConfigurationDto>> GetListAsync();
    Task<DatabaseProviderConfigurationDto> UpdateAsync(DatabaseProviderType providerType, UpdateDatabaseProviderConfigurationDto input);
}
