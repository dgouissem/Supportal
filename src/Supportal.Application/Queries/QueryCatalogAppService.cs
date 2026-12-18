using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Supportal.Auditing;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.Permissions;
using Supportal.TargetDatabases;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Content;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace Supportal.Queries;

[Authorize(SupportalPermissions.Queries.Default)]
public class QueryCatalogAppService : SupportalAppService, IQueryCatalogAppService
{
    private readonly IRepository<PredefinedQuery, Guid> _queryRepository;
    private readonly IRepository<QueryExecutionLog, Guid> _logRepository;
    private readonly IDatabasePermissionValidator _permissionValidator;
    private readonly IDatabaseContextResolver _resolver;
    private readonly IDatabaseQueryExecutor _executor;
    private readonly DataCorrectionManager _correctionManager;
    private readonly SupportalAuditWriter _auditWriter;

    public QueryCatalogAppService(
        IRepository<PredefinedQuery, Guid> queryRepository,
        IRepository<QueryExecutionLog, Guid> logRepository,
        IDatabasePermissionValidator permissionValidator,
        IDatabaseContextResolver resolver,
        IDatabaseQueryExecutor executor,
        DataCorrectionManager correctionManager,
        SupportalAuditWriter auditWriter)
    {
        _queryRepository = queryRepository;
        _logRepository = logRepository;
        _permissionValidator = permissionValidator;
        _resolver = resolver;
        _executor = executor;
        _correctionManager = correctionManager;
        _auditWriter = auditWriter;
    }

    public virtual async Task<ListResultDto<CatalogQueryDto>> GetListAsync(Guid contextId, GetQueriesInput input)
    {
        var access = await _permissionValidator.CheckAsync(contextId, ContextCapability.ExecuteQueries);
        var queries = await AsyncExecuter.ToListAsync((await _queryRepository.WithDetailsAsync())
            .Where(q => q.DatabaseContextId == contextId && q.IsActive && q.CurrentVersionNumber != null)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), q => q.Name.Contains(input.Filter!) || q.Code.Contains(input.Filter!) || (q.Description != null && q.Description.Contains(input.Filter!)))
            .WhereIf(!input.Category.IsNullOrWhiteSpace(), q => q.Category == input.Category));

        var result = new List<CatalogQueryDto>();
        foreach (var query in queries.OrderBy(q => q.Category).ThenBy(q => q.Name))
        {
            if (query.RequiredPermission != null && !await AuthorizationService.IsGrantedAsync(query.RequiredPermission))
            {
                continue;
            }

            result.Add(await ToCatalogDtoAsync(query, access));
        }

        return new ListResultDto<CatalogQueryDto>(result);
    }

    public virtual async Task<CatalogQueryDto> GetAsync(Guid contextId, Guid queryId)
    {
        var access = await _permissionValidator.CheckAsync(contextId, ContextCapability.ExecuteQueries);
        var query = await GetVisibleQueryAsync(contextId, queryId, null);
        return await ToCatalogDtoAsync(query, access);
    }

    [Authorize(SupportalPermissions.Queries.Execute)]
    public virtual async Task<QueryResultDto> ExecuteAsync(Guid contextId, Guid queryId, ExecuteQueryInput input)
    {
        var (result, log, version) = await RunAsync(contextId, queryId, input, isExport: false);
        var take = Math.Clamp(input.MaxResultCount, 1, 1000);
        var skip = Math.Max(0, input.SkipCount);
        return new QueryResultDto
        {
            ExecutionId = log.Id,
            VersionNumber = version,
            Columns = result.Columns.ToList(),
            Rows = result.Rows.Skip(skip).Take(take).Select(r => r.Select(ColumnValueConverter.ToInvariantString).ToList()).ToList(),
            TotalCount = result.Rows.Count,
            Truncated = result.Truncated,
            ElapsedMilliseconds = result.ElapsedMilliseconds
        };
    }

    [Authorize(SupportalPermissions.Queries.Export)]
    public virtual async Task<IRemoteStreamContent> ExportAsync(Guid contextId, Guid queryId, ExecuteQueryInput input)
    {
        await _permissionValidator.CheckAsync(contextId, ContextCapability.Export);
        var (result, _, _) = await RunAsync(contextId, queryId, input, isExport: true);

        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", result.Columns.Select(Csv)));
        foreach (var row in result.Rows)
        {
            sb.AppendLine(string.Join(",", row.Select(v => Csv(ColumnValueConverter.ToInvariantString(v)))));
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return new RemoteStreamContent(new MemoryStream(bytes), $"query-{queryId:N}-{Clock.Now:yyyyMMddHHmmss}.csv", "text/csv");
    }

    public virtual async Task<PagedResultDto<QueryExecutionLogDto>> GetExecutionsAsync(Guid contextId, GetQueryExecutionsInput input)
    {
        await _permissionValidator.CheckAsync(contextId, ContextCapability.ExecuteQueries);
        var userId = CurrentUser.Id;
        var showAll = !input.OnlyMine && await AuthorizationService.IsGrantedAsync(SupportalPermissions.AuditLogs);
        var query = (await _logRepository.GetQueryableAsync())
            .Where(l => l.DatabaseContextId == contextId)
            .WhereIf(input.QueryId.HasValue, l => l.PredefinedQueryId == input.QueryId)
            .WhereIf(!showAll, l => l.UserId == userId);
        var total = await AsyncExecuter.CountAsync(query);
        var items = await AsyncExecuter.ToListAsync(query.OrderByDescending(l => l.CreationTime).Skip(input.SkipCount).Take(input.MaxResultCount));
        return new PagedResultDto<QueryExecutionLogDto>(total, items.Select(i => i.ToDto()).ToList());
    }

    /// <summary>
    /// Validates the context, the user, the query (same context, active, approved, read-only), binds parameters,
    /// executes with read credentials inside a rolled-back transaction, and logs the execution whatever the outcome.
    /// </summary>
    private async Task<(TabularResult Result, QueryExecutionLog Log, int Version)> RunAsync(Guid contextId, Guid queryId, ExecuteQueryInput input, bool isExport)
    {
        await _permissionValidator.CheckAsync(contextId, ContextCapability.ExecuteQueries);
        var query = await GetVisibleQueryAsync(contextId, queryId, QueryKind.ReadOnly);
        if (isExport && !query.AllowExport)
        {
            throw new BusinessException(SupportalErrorCodes.QueryExportNotAllowed);
        }

        var version = query.CurrentVersion!;
        var bound = QueryParameterBinder.Bind(version, input.Parameters);
        var resolved = await _resolver.ResolveAsync(contextId, DatabaseAccessIntent.Read);
        var parametersJson = JsonSerializer.Serialize(bound.ToDictionary(kv => kv.Key, kv => ColumnValueConverter.ToInvariantString(kv.Value)));

        var log = new QueryExecutionLog(GuidGenerator.Create(), contextId, resolved.Name, query.Id, query.Code, version.VersionNumber,
            CurrentUser.Id, CurrentUser.UserName, parametersJson, isExport, _auditWriter.CorrelationId, Clock.Now);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var maxRows = Math.Min(query.MaxResultRows, resolved.MaxResultRows);
            var command = new QueryCommand(version.SqlText, version.StoredProcedureName, bound, Math.Min(query.TimeoutSeconds, resolved.MaxQueryExecutionSeconds));
            var result = await _executor.ExecuteReadAsync(resolved, command, maxRows);
            log.Complete(QueryExecutionStatus.Succeeded, result.Rows.Count, result.Truncated, stopwatch.ElapsedMilliseconds, null);
            await SaveLogAsync(log);
            await _auditWriter.WriteAccessAsync(resolved, isExport ? DataAccessType.QueryExported : DataAccessType.QueryExecuted,
                OperationOutcome.Succeeded, queryId: query.Id, queryVersion: version.VersionNumber, rowCount: result.Rows.Count);
            return (result, log, version.VersionNumber);
        }
        catch (Exception ex)
        {
            var message = ex is BusinessException be ? be.Code : "Unexpected error";
            log.Complete(ex is OperationCanceledException ? QueryExecutionStatus.Cancelled : QueryExecutionStatus.Failed, 0, false, stopwatch.ElapsedMilliseconds, message);
            await SaveLogAsync(log);
            await _auditWriter.WriteAccessAsync(resolved, isExport ? DataAccessType.QueryExported : DataAccessType.QueryExecuted,
                OperationOutcome.Failed, queryId: query.Id, queryVersion: version.VersionNumber, details: message);
            throw;
        }
    }

    private async Task SaveLogAsync(QueryExecutionLog log)
    {
        using var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: false);
        await _logRepository.InsertAsync(log);
        await uow.CompleteAsync();
    }

    private async Task<PredefinedQuery> GetVisibleQueryAsync(Guid contextId, Guid queryId, QueryKind? kind)
    {
        // Loads the query only if it belongs to the requested context: a query id from another context is "not found".
        var query = await _correctionManager.GetRunnableQueryAsync(contextId, queryId, kind);

        if (query.RequiredPermission != null && !await AuthorizationService.IsGrantedAsync(query.RequiredPermission))
        {
            throw new BusinessException(SupportalErrorCodes.QueryNotFound);
        }

        return query;
    }

    private async Task<CatalogQueryDto> ToCatalogDtoAsync(PredefinedQuery query, ContextAccess access)
    {
        var version = query.CurrentVersion!;
        return new CatalogQueryDto
        {
            Id = query.Id,
            Code = query.Code,
            Name = query.Name,
            Description = query.Description,
            BusinessPurpose = query.BusinessPurpose,
            Category = query.Category,
            Kind = query.Kind,
            RiskLevel = query.RiskLevel,
            VersionNumber = version.VersionNumber,
            ExpectedColumns = version.ExpectedColumns,
            CanExport = query.AllowExport && query.Kind == QueryKind.ReadOnly && access.CanExport
                        && await AuthorizationService.IsGrantedAsync(SupportalPermissions.Queries.Export),
            Parameters = version.Parameters.OrderBy(p => p.Order).Select(p => p.ToDto()).ToList()
        };
    }

    private static string Csv(string? value)
    {
        if (value == null)
        {
            return string.Empty;
        }

        // Neutralise spreadsheet formula injection and quote as needed.
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]))
        {
            value = "'" + value;
        }

        return value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
}
