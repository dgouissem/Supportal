using Microsoft.AspNetCore.Authorization;
using Supportal.Auditing;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.Permissions;
using Supportal.TargetDatabases;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace Supportal.DataExplorer;

[Authorize(SupportalPermissions.DataExplorer)]
public class DataExplorerAppService : SupportalAppService, IDataExplorerAppService
{
    private readonly IRepository<AuthorizedSchema, Guid> _schemaRepository;
    private readonly IRepository<AuthorizedTable, Guid> _tableRepository;
    private readonly IDatabasePermissionValidator _permissionValidator;
    private readonly IDatabaseContextResolver _resolver;
    private readonly IDatabaseRecordManager _recordManager;
    private readonly DataCorrectionManager _correctionManager;
    private readonly SupportalAuditWriter _auditWriter;

    public DataExplorerAppService(
        IRepository<AuthorizedSchema, Guid> schemaRepository,
        IRepository<AuthorizedTable, Guid> tableRepository,
        IDatabasePermissionValidator permissionValidator,
        IDatabaseContextResolver resolver,
        IDatabaseRecordManager recordManager,
        DataCorrectionManager correctionManager,
        SupportalAuditWriter auditWriter)
    {
        _schemaRepository = schemaRepository;
        _tableRepository = tableRepository;
        _permissionValidator = permissionValidator;
        _resolver = resolver;
        _recordManager = recordManager;
        _correctionManager = correctionManager;
        _auditWriter = auditWriter;
    }

    public virtual async Task<ListResultDto<ExplorerSchemaDto>> GetNavigationAsync(Guid contextId)
    {
        var access = await CheckBrowseAsync(contextId);
        var schemas = await _schemaRepository.GetListAsync(s => s.DatabaseContextId == contextId && s.IsEnabled);
        var tables = await AsyncExecuter.ToListAsync((await _tableRepository.WithDetailsAsync())
            .Where(t => t.DatabaseContextId == contextId && t.IsEnabled));

        var result = new List<ExplorerSchemaDto>();
        foreach (var schema in schemas.OrderBy(s => s.SchemaName))
        {
            var dto = new ExplorerSchemaDto { SchemaName = schema.SchemaName };
            foreach (var table in tables.Where(t => t.AuthorizedSchemaId == schema.Id).OrderBy(t => t.DisplayName))
            {
                if (!await _permissionValidator.IsTableAllowedAsync(access, table, RecordOperation.View))
                {
                    continue;
                }

                dto.Tables.Add(await ToTableDtoAsync(access, table, new ExplorerTableDto()));
            }

            if (dto.Tables.Count > 0)
            {
                result.Add(dto);
            }
        }

        return new ListResultDto<ExplorerSchemaDto>(result);
    }

    public virtual async Task<ExplorerTableMetadataDto> GetTableMetadataAsync(Guid contextId, Guid tableId)
    {
        var access = await CheckBrowseAsync(contextId);
        var table = await _correctionManager.GetAuthorizedTableAsync(contextId, tableId);
        await _permissionValidator.CheckTableAsync(access, table, RecordOperation.View);
        var resolved = await _resolver.ResolveAsync(contextId, DatabaseAccessIntent.Read);
        var canSeeSensitive = await CanViewSensitiveAsync(access);

        var dto = await ToTableDtoAsync(access, table, new ExplorerTableMetadataDto());
        dto.MaxResultCount = Math.Min(table.MaxResultCount, resolved.MaxResultRows);
        dto.DefaultPageSize = resolved.DefaultPageSize;
        dto.Columns = table.Columns
            .Where(c => c.IsVisible)
            .OrderBy(c => c.Ordinal)
            .Select(c => new ExplorerColumnDto
            {
                Name = c.ColumnName,
                DisplayName = c.DisplayName ?? c.ColumnName,
                DataKind = c.DataKind,
                DataType = c.DataType,
                MaxLength = c.MaxLength,
                IsPrimaryKey = c.IsPrimaryKey,
                IsNullable = c.IsNullable,
                IsRequired = c.IsRequired,
                IsDisplayColumn = c.IsDisplayColumn,
                IsSensitive = c.IsSensitive,
                IsMasked = c.IsSensitive && !canSeeSensitive,
                IsSearchable = c.IsSearchable,
                IsFilterable = c.IsFilterable && (!c.IsSensitive || canSeeSensitive),
                IsSortable = c.IsSortable && (!c.IsSensitive || canSeeSensitive),
                CanUpdate = c.CanUpdate && (!c.IsSensitive || canSeeSensitive),
                CanSetOnCreate = c.CanSetOnCreate && (!c.IsSensitive || canSeeSensitive),
                ValidationRegex = c.ValidationRegex
            }).ToList();
        return dto;
    }

    public virtual async Task<RecordPageDto> GetRecordsAsync(Guid contextId, Guid tableId, GetRecordsInput input)
    {
        var access = await CheckBrowseAsync(contextId);
        var table = await _correctionManager.GetAuthorizedTableAsync(contextId, tableId);
        await _permissionValidator.CheckTableAsync(access, table, RecordOperation.View);
        var resolved = await _resolver.ResolveAsync(contextId, DatabaseAccessIntent.Read);
        var canSeeSensitive = await CanViewSensitiveAsync(access);

        var visible = table.VisibleColumns;
        var gridColumns = visible.Where(c => c.IsDisplayColumn || c.IsPrimaryKey).ToList();
        if (gridColumns.Count == 0)
        {
            gridColumns = visible.ToList();
        }

        // Key columns are always returned so rows can be opened, even when hidden from the grid.
        foreach (var key in table.PrimaryKeyColumns.Where(k => !gridColumns.Contains(k)))
        {
            gridColumns.Insert(0, key);
        }

        var filters = new List<RecordFilter>();
        foreach (var filter in input.Filters)
        {
            var column = table.FindColumn(filter.Column);
            if (column == null || !column.IsFilterable || (column.IsSensitive && !canSeeSensitive))
            {
                throw new BusinessException(SupportalErrorCodes.ColumnNotAuthorized).WithData("column", filter.Column);
            }

            var value = filter.Operator is FilterOperator.Contains or FilterOperator.StartsWith
                ? filter.Value
                : ColumnValueConverter.FromInvariantString(column.DataKind, filter.Value, column.ColumnName);
            filters.Add(new RecordFilter(column.ColumnName, filter.Operator, value));
        }

        string? sort = null;
        if (!string.IsNullOrWhiteSpace(input.SortColumn))
        {
            var column = table.FindColumn(input.SortColumn);
            if (column == null || !column.IsSortable || (column.IsSensitive && !canSeeSensitive))
            {
                throw new BusinessException(SupportalErrorCodes.ColumnNotAuthorized).WithData("column", input.SortColumn);
            }

            sort = column.ColumnName;
        }

        var searchColumns = visible.Where(c => c.IsSearchable && c.DataKind == ColumnDataKind.String).Select(c => c.ColumnName).ToList();
        var maxRows = Math.Min(table.MaxResultCount, resolved.MaxResultRows);
        var take = Math.Clamp(input.MaxResultCount, 1, maxRows);
        var skip = Math.Clamp(input.SkipCount, 0, Math.Max(0, maxRows - take));

        try
        {
            var result = await _recordManager.QueryAsync(resolved, TableDescriptor.ForRead(table), new RecordQuery
            {
                SelectColumns = gridColumns.Select(c => c.ColumnName).ToList(),
                Filters = filters,
                SearchText = input.Search,
                SearchColumns = searchColumns,
                SortColumn = sort,
                SortDescending = input.SortDescending,
                Skip = skip,
                Take = take
            });

            await _auditWriter.WriteAccessAsync(resolved, DataAccessType.BrowseRecords, OperationOutcome.Succeeded,
                table.SchemaName, table.TableName, rowCount: result.Rows.Count,
                details: $"search={(string.IsNullOrEmpty(input.Search) ? "-" : "yes")}; filters={filters.Count}; skip={skip}");

            var page = new RecordPageDto
            {
                Columns = result.Columns.ToList(),
                TotalCount = Math.Min(result.TotalCount ?? result.Rows.Count, maxRows),
                ElapsedMilliseconds = result.ElapsedMilliseconds
            };
            foreach (var row in result.Rows)
            {
                page.Rows.Add(FormatRow(table, result.Columns, row, canSeeSensitive));
            }

            return page;
        }
        catch (Exception ex)
        {
            await _auditWriter.WriteAccessAsync(resolved, DataAccessType.BrowseRecords, OperationOutcome.Failed, table.SchemaName, table.TableName, details: ex.Message);
            throw;
        }
    }

    public virtual async Task<RecordDto> GetRecordAsync(Guid contextId, Guid tableId, GetRecordInput input)
    {
        var access = await CheckBrowseAsync(contextId);
        var table = await _correctionManager.GetAuthorizedTableAsync(contextId, tableId);
        await _permissionValidator.CheckTableAsync(access, table, RecordOperation.View);
        var resolved = await _resolver.ResolveAsync(contextId, DatabaseAccessIntent.Read);
        var canSeeSensitive = await CanViewSensitiveAsync(access);

        var (key, canonical) = DataCorrectionManager.ParseKey(table, input.Key);
        var keyJson = DataCorrectionManager.SerializeKey(canonical);
        var values = await _recordManager.GetAsync(resolved, TableDescriptor.ForRead(table), key);
        await _auditWriter.WriteAccessAsync(resolved, DataAccessType.ViewRecord,
            values == null ? OperationOutcome.Failed : OperationOutcome.Succeeded, table.SchemaName, table.TableName, keyJson);
        if (values == null)
        {
            throw new BusinessException(SupportalErrorCodes.RecordNotFound);
        }

        var columns = table.VisibleColumns.Select(c => c.ColumnName).ToList();
        return new RecordDto
        {
            Key = canonical,
            Values = FormatRow(table, columns, columns.Select(c => values.GetValueOrDefault(c)).ToArray(), canSeeSensitive)
        };
    }

    private async Task<ContextAccess> CheckBrowseAsync(Guid contextId)
    {
        try
        {
            return await _permissionValidator.CheckAsync(contextId, ContextCapability.Browse);
        }
        catch
        {
            await _auditWriter.WriteAccessAsync(DataAccessType.AccessDenied, OperationOutcome.Denied, contextId, details: "Browse denied.");
            throw;
        }
    }

    private async Task<bool> CanViewSensitiveAsync(ContextAccess access) =>
        access.CanViewSensitive && await AuthorizationService.IsGrantedAsync(SupportalPermissions.Records.ViewSensitive);

    private async Task<T> ToTableDtoAsync<T>(ContextAccess access, AuthorizedTable table, T dto) where T : ExplorerTableDto
    {
        dto.Id = table.Id;
        dto.SchemaName = table.SchemaName;
        dto.TableName = table.TableName;
        dto.DisplayName = table.DisplayName;
        dto.Description = table.Description;
        dto.ObjectType = table.ObjectType;
        dto.RiskLevel = table.RiskLevel;
        dto.CanCreate = await _permissionValidator.IsTableAllowedAsync(access, table, RecordOperation.Create)
                        && await AuthorizationService.IsGrantedAsync(SupportalPermissions.Records.Create);
        dto.CanUpdate = await _permissionValidator.IsTableAllowedAsync(access, table, RecordOperation.Update)
                        && await AuthorizationService.IsGrantedAsync(SupportalPermissions.Records.Update);
        dto.CanDelete = await _permissionValidator.IsTableAllowedAsync(access, table, RecordOperation.Delete)
                        && await AuthorizationService.IsGrantedAsync(SupportalPermissions.Records.Delete);
        return dto;
    }

    private static Dictionary<string, string?> FormatRow(AuthorizedTable table, IReadOnlyList<string> columns, object?[] row, bool canSeeSensitive)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < columns.Count; i++)
        {
            var column = table.FindColumn(columns[i]);
            var text = ColumnValueConverter.ToInvariantString(row[i]);
            if (column?.DataKind == ColumnDataKind.Binary && text?.Length > 128)
            {
                text = text[..128] + "…";
            }

            values[columns[i]] = column is { IsSensitive: true } && !canSeeSensitive ? SensitiveValueMasker.MaskIf(true, text) : text;
        }

        return values;
    }
}
