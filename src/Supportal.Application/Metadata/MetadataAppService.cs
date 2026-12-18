using Microsoft.AspNetCore.Authorization;
using Supportal.Auditing;
using Supportal.DatabaseContexts;
using Supportal.Permissions;
using Supportal.TargetDatabases;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;

namespace Supportal.Metadata;

[Authorize(SupportalPermissions.Metadata.Default)]
public class MetadataAppService : SupportalAppService, IMetadataAppService
{
    private readonly IRepository<DatabaseContext, Guid> _contextRepository;
    private readonly IRepository<AuthorizedSchema, Guid> _schemaRepository;
    private readonly IRepository<AuthorizedTable, Guid> _tableRepository;
    private readonly IDatabaseContextResolver _resolver;
    private readonly DatabaseContextResolver _concreteResolver;
    private readonly IDatabaseMetadataProvider _metadataProvider;
    private readonly SupportalAuditWriter _auditWriter;

    public MetadataAppService(
        IRepository<DatabaseContext, Guid> contextRepository,
        IRepository<AuthorizedSchema, Guid> schemaRepository,
        IRepository<AuthorizedTable, Guid> tableRepository,
        IDatabaseContextResolver resolver,
        DatabaseContextResolver concreteResolver,
        IDatabaseMetadataProvider metadataProvider,
        SupportalAuditWriter auditWriter)
    {
        _contextRepository = contextRepository;
        _schemaRepository = schemaRepository;
        _tableRepository = tableRepository;
        _resolver = resolver;
        _concreteResolver = concreteResolver;
        _metadataProvider = metadataProvider;
        _auditWriter = auditWriter;
    }

    [Authorize(SupportalPermissions.Metadata.Discover)]
    public virtual async Task<ListResultDto<string>> DiscoverSchemasAsync(Guid contextId)
    {
        var resolved = await ResolveForDiscoveryAsync(contextId);
        var schemas = await _metadataProvider.GetSchemasAsync(resolved);
        await _auditWriter.WriteAccessAsync(resolved, DataAccessType.MetadataDiscovered, OperationOutcome.Succeeded, details: "schemas");
        return new ListResultDto<string>(schemas.ToList());
    }

    [Authorize(SupportalPermissions.Metadata.Discover)]
    public virtual async Task<ListResultDto<DiscoveredObjectDto>> DiscoverObjectsAsync(Guid contextId, string? schemaName)
    {
        if (schemaName != null)
        {
            SqlIdentifier.Ensure(schemaName, nameof(schemaName));
        }

        var resolved = await ResolveForDiscoveryAsync(contextId);
        var objects = await _metadataProvider.GetObjectsAsync(resolved, schemaName);
        var configured = await _tableRepository.GetListAsync(t => t.DatabaseContextId == contextId);
        await _auditWriter.WriteAccessAsync(resolved, DataAccessType.MetadataDiscovered, OperationOutcome.Succeeded, schemaName: schemaName, details: "objects");

        return new ListResultDto<DiscoveredObjectDto>(objects.Select(o => new DiscoveredObjectDto
        {
            SchemaName = o.SchemaName,
            Name = o.Name,
            ObjectType = o.ObjectType,
            AuthorizedTableId = configured.FirstOrDefault(t =>
                string.Equals(t.SchemaName, o.SchemaName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(t.TableName, o.Name, StringComparison.OrdinalIgnoreCase))?.Id
        }).ToList());
    }

    public virtual async Task<ListResultDto<AuthorizedSchemaDto>> GetSchemasAsync(Guid contextId)
    {
        var schemas = await _schemaRepository.GetListAsync(s => s.DatabaseContextId == contextId);
        return new ListResultDto<AuthorizedSchemaDto>(schemas.OrderBy(s => s.SchemaName).Select(s => s.ToDto()).ToList());
    }

    [Authorize(SupportalPermissions.Metadata.Manage)]
    public virtual async Task<AuthorizedSchemaDto> CreateSchemaAsync(Guid contextId, CreateAuthorizedSchemaDto input)
    {
        _ = await _contextRepository.GetAsync(contextId);
        var existing = await _schemaRepository.FirstOrDefaultAsync(s => s.DatabaseContextId == contextId && s.SchemaName == input.SchemaName);
        if (existing != null)
        {
            return existing.ToDto();
        }

        var schema = new AuthorizedSchema(GuidGenerator.Create(), contextId, input.SchemaName, input.Description);
        await _schemaRepository.InsertAsync(schema, autoSave: true);
        return schema.ToDto();
    }

    [Authorize(SupportalPermissions.Metadata.Manage)]
    public virtual async Task<AuthorizedSchemaDto> UpdateSchemaAsync(Guid contextId, Guid schemaId, UpdateAuthorizedSchemaDto input)
    {
        var schema = await _schemaRepository.GetAsync(schemaId);
        EnsureContext(schema.DatabaseContextId, contextId);
        schema.Update(input.Description, input.IsEnabled);
        await _schemaRepository.UpdateAsync(schema, autoSave: true);
        return schema.ToDto();
    }

    public virtual async Task<ListResultDto<AuthorizedTableDto>> GetTablesAsync(Guid contextId)
    {
        var query = (await _tableRepository.WithDetailsAsync()).Where(t => t.DatabaseContextId == contextId);
        var tables = await AsyncExecuter.ToListAsync(query);
        return new ListResultDto<AuthorizedTableDto>(tables.OrderBy(t => t.SchemaName).ThenBy(t => t.TableName).Select(t => t.ToDto()).ToList());
    }

    public virtual async Task<AuthorizedTableDto> GetTableAsync(Guid contextId, Guid tableId) =>
        (await GetTableEntityAsync(contextId, tableId)).ToDto();

    [Authorize(SupportalPermissions.Metadata.Manage)]
    public virtual async Task<AuthorizedTableDto> ImportTableAsync(Guid contextId, ImportTableInput input)
    {
        var resolved = await ResolveForDiscoveryAsync(contextId);
        if (await _tableRepository.AnyAsync(t => t.DatabaseContextId == contextId && t.SchemaName == input.SchemaName && t.TableName == input.TableName))
        {
            throw new BusinessException(SupportalErrorCodes.TableAlreadyConfigured);
        }

        var discovered = await _metadataProvider.DescribeTableAsync(resolved, input.SchemaName, input.TableName)
                         ?? throw new BusinessException(SupportalErrorCodes.TableNotAuthorized);

        var schema = await _schemaRepository.FirstOrDefaultAsync(s => s.DatabaseContextId == contextId && s.SchemaName == discovered.SchemaName);
        if (schema == null)
        {
            // Importing a table registers its schema, disabled until an administrator enables it.
            schema = new AuthorizedSchema(GuidGenerator.Create(), contextId, discovered.SchemaName);
            schema.Update(null, isEnabled: false);
            await _schemaRepository.InsertAsync(schema, autoSave: true);
        }

        var table = new AuthorizedTable(GuidGenerator.Create(), contextId, schema.Id, discovered.SchemaName, discovered.TableName, discovered.ObjectType);
        ApplyStructure(table, discovered);
        await _tableRepository.InsertAsync(table, autoSave: true);
        return table.ToDto();
    }

    [Authorize(SupportalPermissions.Metadata.Manage)]
    public virtual async Task<AuthorizedTableDto> RefreshTableAsync(Guid contextId, Guid tableId)
    {
        var table = await GetTableEntityAsync(contextId, tableId);
        var resolved = await ResolveForDiscoveryAsync(contextId);
        var discovered = await _metadataProvider.DescribeTableAsync(resolved, table.SchemaName, table.TableName)
                         ?? throw new BusinessException(SupportalErrorCodes.TableNotAuthorized);

        foreach (var removed in table.Columns.Where(c => discovered.Columns.All(d => !string.Equals(d.Name, c.ColumnName, StringComparison.OrdinalIgnoreCase))).ToList())
        {
            table.RemoveColumn(removed.ColumnName);
        }

        ApplyStructure(table, discovered);
        await _tableRepository.UpdateAsync(table, autoSave: true);
        return table.ToDto();
    }

    [Authorize(SupportalPermissions.Metadata.Manage)]
    public virtual async Task<AuthorizedTableDto> UpdateTableAsync(Guid contextId, Guid tableId, UpdateAuthorizedTableDto input)
    {
        var table = await GetTableEntityAsync(contextId, tableId);
        table.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);
        if (input.PrimaryKeyColumns is { Count: > 0 })
        {
            table.SetPrimaryKey(input.PrimaryKeyColumns);
        }

        table.Configure(input.DisplayName, input.Description, input.IsEnabled, input.AllowedOperations, input.RiskLevel,
            input.MaxResultCount, input.MaxAffectedRecords, input.AlwaysRequireApproval, input.DefaultSortColumn);
        await _tableRepository.UpdateAsync(table, autoSave: true);
        return table.ToDto();
    }

    [Authorize(SupportalPermissions.Metadata.Manage)]
    public virtual async Task<AuthorizedTableDto> UpdateColumnsAsync(Guid contextId, Guid tableId, List<UpdateAuthorizedColumnDto> input)
    {
        var table = await GetTableEntityAsync(contextId, tableId);
        foreach (var item in input)
        {
            var column = table.FindColumn(item.ColumnName)
                         ?? throw new BusinessException(SupportalErrorCodes.ColumnNotAuthorized).WithData("column", item.ColumnName);
            column.Configure(item.DisplayName, item.IsVisible, item.IsDisplayColumn, item.IsEditable, item.IsProtected, item.IsSensitive,
                item.IsSearchable, item.IsFilterable, item.IsSortable, item.IsRequired, item.IsConcurrencyToken, item.ValidationRegex);
        }

        await _tableRepository.UpdateAsync(table, autoSave: true);
        return table.ToDto();
    }

    [Authorize(SupportalPermissions.Metadata.Manage)]
    public virtual async Task<AuthorizedTableDto> SetOperationPermissionAsync(Guid contextId, Guid tableId, SetTableOperationPermissionDto input)
    {
        var table = await GetTableEntityAsync(contextId, tableId);
        table.SetOperationPermission(GuidGenerator.Create(), input.ProviderName, input.ProviderKey, input.AllowedOperations);
        await _tableRepository.UpdateAsync(table, autoSave: true);
        return table.ToDto();
    }

    [Authorize(SupportalPermissions.Metadata.Manage)]
    public virtual async Task DeleteTableAsync(Guid contextId, Guid tableId)
    {
        var table = await GetTableEntityAsync(contextId, tableId);
        // Soft delete: corrections and audit records keep referring to it.
        await _tableRepository.DeleteAsync(table);
    }

    private async Task<AuthorizedTable> GetTableEntityAsync(Guid contextId, Guid tableId)
    {
        var table = await _tableRepository.GetAsync(tableId);
        EnsureContext(table.DatabaseContextId, contextId);
        return table;
    }

    /// <summary>Discovery is allowed on inactive (draft) contexts so they can be configured before activation.</summary>
    private async Task<ResolvedDatabaseContext> ResolveForDiscoveryAsync(Guid contextId)
    {
        var context = await _contextRepository.GetAsync(contextId);
        return context.IsUsable
            ? await _resolver.ResolveAsync(contextId, DatabaseAccessIntent.Read)
            : await _concreteResolver.ResolveForConnectionTestAsync(contextId);
    }

    private void ApplyStructure(AuthorizedTable table, DiscoveredTable discovered)
    {
        foreach (var column in discovered.Columns)
        {
            table.UpsertColumn(GuidGenerator.Create(), column.Name, column.DataType, column.DataKind, column.MaxLength,
                column.IsNullable, column.IsIdentity, column.IsComputed, column.Ordinal);
        }

        if (discovered.PrimaryKey.Count > 0)
        {
            table.SetPrimaryKey(discovered.PrimaryKey);
        }
    }

    private static void EnsureContext(Guid actual, Guid expected)
    {
        if (actual != expected)
        {
            throw new BusinessException(SupportalErrorCodes.ContextMismatch);
        }
    }
}
