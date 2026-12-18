using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Supportal.Queries;

/// <summary>Administration of the context-scoped query catalog, with versioning and four-eyes approval.</summary>
public interface IQueryManagementAppService : IApplicationService
{
    Task<ListResultDto<PredefinedQueryDto>> GetListAsync(Guid contextId);
    Task<PredefinedQueryDto> GetAsync(Guid contextId, Guid id);
    Task<PredefinedQueryDto> CreateAsync(Guid contextId, CreatePredefinedQueryDto input);
    Task<PredefinedQueryDto> UpdateAsync(Guid contextId, Guid id, UpdatePredefinedQueryDto input);
    Task<PredefinedQueryDto> AddVersionAsync(Guid contextId, Guid id, CreateQueryVersionDto input);
    Task<PredefinedQueryDto> SubmitVersionAsync(Guid contextId, Guid id, int versionNumber);
    Task<PredefinedQueryDto> ApproveVersionAsync(Guid contextId, Guid id, int versionNumber, ReviewQueryVersionDto input);
    Task<PredefinedQueryDto> RejectVersionAsync(Guid contextId, Guid id, int versionNumber, ReviewQueryVersionDto input);
    Task<PredefinedQueryDto> ActivateAsync(Guid contextId, Guid id);
    Task<PredefinedQueryDto> DeactivateAsync(Guid contextId, Guid id);
    Task<ListResultDto<PendingQueryVersionDto>> GetPendingVersionsAsync();
}

/// <summary>Support engineers: browse and run approved read-only queries of the selected context.</summary>
public interface IQueryCatalogAppService : IApplicationService
{
    Task<ListResultDto<CatalogQueryDto>> GetListAsync(Guid contextId, GetQueriesInput input);
    Task<CatalogQueryDto> GetAsync(Guid contextId, Guid queryId);
    Task<QueryResultDto> ExecuteAsync(Guid contextId, Guid queryId, ExecuteQueryInput input);
    Task<IRemoteStreamContent> ExportAsync(Guid contextId, Guid queryId, ExecuteQueryInput input);
    Task<PagedResultDto<QueryExecutionLogDto>> GetExecutionsAsync(Guid contextId, GetQueryExecutionsInput input);
}
