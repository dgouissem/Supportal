using Microsoft.AspNetCore.Authorization;
using Supportal.DatabaseContexts;
using Supportal.Permissions;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace Supportal.Queries;

[Authorize(SupportalPermissions.Queries.Default)]
public class QueryManagementAppService : SupportalAppService, IQueryManagementAppService
{
    private readonly IRepository<PredefinedQuery, Guid> _repository;
    private readonly IRepository<DatabaseContext, Guid> _contextRepository;
    private readonly QueryManager _queryManager;

    public QueryManagementAppService(
        IRepository<PredefinedQuery, Guid> repository,
        IRepository<DatabaseContext, Guid> contextRepository,
        QueryManager queryManager)
    {
        _repository = repository;
        _contextRepository = contextRepository;
        _queryManager = queryManager;
    }

    [Authorize(SupportalPermissions.Queries.Manage)]
    public virtual async Task<ListResultDto<PredefinedQueryDto>> GetListAsync(Guid contextId)
    {
        var queries = await AsyncExecuter.ToListAsync((await _repository.WithDetailsAsync()).Where(q => q.DatabaseContextId == contextId));
        return new ListResultDto<PredefinedQueryDto>(queries.OrderBy(q => q.Category).ThenBy(q => q.Name).Select(q => q.ToDto()).ToList());
    }

    [Authorize(SupportalPermissions.Queries.Manage)]
    public virtual async Task<PredefinedQueryDto> GetAsync(Guid contextId, Guid id) => (await GetEntityAsync(contextId, id)).ToDto();

    [Authorize(SupportalPermissions.Queries.Manage)]
    public virtual async Task<PredefinedQueryDto> CreateAsync(Guid contextId, CreatePredefinedQueryDto input)
    {
        var query = await _queryManager.CreateAsync(contextId, input.Code, input.Name, input.Kind);
        query.Update(input.Name, input.Description, input.BusinessPurpose, input.Category, input.RiskLevel,
            input.TimeoutSeconds, input.MaxResultRows, input.AllowExport, input.RequiredPermission);
        AddVersion(query, input.InitialVersion);
        await _repository.InsertAsync(query, autoSave: true);
        return query.ToDto();
    }

    [Authorize(SupportalPermissions.Queries.Manage)]
    public virtual async Task<PredefinedQueryDto> UpdateAsync(Guid contextId, Guid id, UpdatePredefinedQueryDto input)
    {
        var query = await GetEntityAsync(contextId, id);
        query.Update(input.Name, input.Description, input.BusinessPurpose, input.Category, input.RiskLevel,
            input.TimeoutSeconds, input.MaxResultRows, input.AllowExport, input.RequiredPermission);
        await _repository.UpdateAsync(query, autoSave: true);
        return query.ToDto();
    }

    [Authorize(SupportalPermissions.Queries.Manage)]
    public virtual async Task<PredefinedQueryDto> AddVersionAsync(Guid contextId, Guid id, CreateQueryVersionDto input)
    {
        var query = await GetEntityAsync(contextId, id);
        AddVersion(query, input);
        await _repository.UpdateAsync(query, autoSave: true);
        return query.ToDto();
    }

    [Authorize(SupportalPermissions.Queries.Manage)]
    public virtual async Task<PredefinedQueryDto> SubmitVersionAsync(Guid contextId, Guid id, int versionNumber)
    {
        var query = await GetEntityAsync(contextId, id);
        query.SubmitVersion(versionNumber);
        await _repository.UpdateAsync(query, autoSave: true);
        return query.ToDto();
    }

    [Authorize(SupportalPermissions.Queries.Approve)]
    public virtual async Task<PredefinedQueryDto> ApproveVersionAsync(Guid contextId, Guid id, int versionNumber, ReviewQueryVersionDto input)
    {
        var query = await GetEntityAsync(contextId, id);
        await _queryManager.ApproveVersionAsync(query, versionNumber, input.Comment);
        await _repository.UpdateAsync(query, autoSave: true);
        return query.ToDto();
    }

    [Authorize(SupportalPermissions.Queries.Approve)]
    public virtual async Task<PredefinedQueryDto> RejectVersionAsync(Guid contextId, Guid id, int versionNumber, ReviewQueryVersionDto input)
    {
        var query = await GetEntityAsync(contextId, id);
        await _queryManager.RejectVersionAsync(query, versionNumber, input.Comment);
        await _repository.UpdateAsync(query, autoSave: true);
        return query.ToDto();
    }

    [Authorize(SupportalPermissions.Queries.Manage)]
    public virtual async Task<PredefinedQueryDto> ActivateAsync(Guid contextId, Guid id)
    {
        var query = await GetEntityAsync(contextId, id);
        query.Activate();
        await _repository.UpdateAsync(query, autoSave: true);
        return query.ToDto();
    }

    [Authorize(SupportalPermissions.Queries.Manage)]
    public virtual async Task<PredefinedQueryDto> DeactivateAsync(Guid contextId, Guid id)
    {
        var query = await GetEntityAsync(contextId, id);
        query.Deactivate();
        await _repository.UpdateAsync(query, autoSave: true);
        return query.ToDto();
    }

    [Authorize(SupportalPermissions.Queries.Approve)]
    public virtual async Task<ListResultDto<PendingQueryVersionDto>> GetPendingVersionsAsync()
    {
        var queries = await AsyncExecuter.ToListAsync((await _repository.WithDetailsAsync())
            .Where(q => q.Versions.Any(v => v.Status == QueryVersionStatus.PendingApproval)));
        var contextIds = queries.Select(q => q.DatabaseContextId).Distinct().ToList();
        var contexts = await _contextRepository.GetListAsync(c => contextIds.Contains(c.Id));

        var result = queries.SelectMany(q => q.Versions
            .Where(v => v.Status == QueryVersionStatus.PendingApproval)
            .Select(v => new PendingQueryVersionDto
            {
                QueryId = q.Id,
                DatabaseContextId = q.DatabaseContextId,
                DatabaseContextName = contexts.FirstOrDefault(c => c.Id == q.DatabaseContextId)?.DisplayPath ?? "?",
                QueryCode = q.Code,
                QueryName = q.Name,
                Kind = q.Kind,
                Version = v.ToDto()
            })).ToList();
        return new ListResultDto<PendingQueryVersionDto>(result);
    }

    private void AddVersion(PredefinedQuery query, CreateQueryVersionDto input)
    {
        var versionId = GuidGenerator.Create();
        var parameters = input.Parameters.Select((p, i) => new QueryParameter(
            GuidGenerator.Create(), versionId, p.Name, p.DataType, p.IsRequired, p.Order == 0 ? i + 1 : p.Order,
            p.DisplayName, p.Description, p.DefaultValue, p.MaxLength, p.MinValue, p.MaxValue, p.ValidationRegex, p.AllowedValues));
        query.AddVersion(versionId, input.DefinitionType, input.SqlText, input.StoredProcedureName, input.ChangeNote,
            input.ExpectedColumns, CurrentUser.UserName, parameters);
    }

    private async Task<PredefinedQuery> GetEntityAsync(Guid contextId, Guid id)
    {
        var query = await _repository.GetAsync(id);
        if (query.DatabaseContextId != contextId)
        {
            throw new BusinessException(SupportalErrorCodes.QueryContextMismatch);
        }

        return query;
    }
}
