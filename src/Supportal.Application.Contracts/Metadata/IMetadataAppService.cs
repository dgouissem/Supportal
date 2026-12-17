using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Supportal.Metadata;

/// <summary>Administration of the per-context allowlist (schemas, tables, columns, operations).</summary>
public interface IMetadataAppService : IApplicationService
{
    Task<ListResultDto<string>> DiscoverSchemasAsync(Guid contextId);
    Task<ListResultDto<DiscoveredObjectDto>> DiscoverObjectsAsync(Guid contextId, string? schemaName);

    Task<ListResultDto<AuthorizedSchemaDto>> GetSchemasAsync(Guid contextId);
    Task<AuthorizedSchemaDto> CreateSchemaAsync(Guid contextId, CreateAuthorizedSchemaDto input);
    Task<AuthorizedSchemaDto> UpdateSchemaAsync(Guid contextId, Guid schemaId, UpdateAuthorizedSchemaDto input);

    Task<ListResultDto<AuthorizedTableDto>> GetTablesAsync(Guid contextId);
    Task<AuthorizedTableDto> GetTableAsync(Guid contextId, Guid tableId);

    /// <summary>Adds a discovered table, disabled, with every column hidden and read-only.</summary>
    Task<AuthorizedTableDto> ImportTableAsync(Guid contextId, ImportTableInput input);

    /// <summary>Re-reads the structure from the target, keeping access settings; removes columns that no longer exist.</summary>
    Task<AuthorizedTableDto> RefreshTableAsync(Guid contextId, Guid tableId);

    Task<AuthorizedTableDto> UpdateTableAsync(Guid contextId, Guid tableId, UpdateAuthorizedTableDto input);
    Task<AuthorizedTableDto> UpdateColumnsAsync(Guid contextId, Guid tableId, List<UpdateAuthorizedColumnDto> input);
    Task<AuthorizedTableDto> SetOperationPermissionAsync(Guid contextId, Guid tableId, SetTableOperationPermissionDto input);
    Task DeleteTableAsync(Guid contextId, Guid tableId);
}
