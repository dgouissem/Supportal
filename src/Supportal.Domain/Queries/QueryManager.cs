using Supportal.DatabaseContexts;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Users;

namespace Supportal.Queries;

public class QueryManager : SupportalDomainService
{
    private readonly IRepository<PredefinedQuery, Guid> _queryRepository;
    private readonly IRepository<DatabaseContext, Guid> _contextRepository;

    public QueryManager(IRepository<PredefinedQuery, Guid> queryRepository, IRepository<DatabaseContext, Guid> contextRepository)
    {
        _queryRepository = queryRepository;
        _contextRepository = contextRepository;
    }

    public virtual async Task<PredefinedQuery> CreateAsync(Guid contextId, string code, string name, QueryKind kind)
    {
        _ = await _contextRepository.FindAsync(contextId) ?? throw new BusinessException(SupportalErrorCodes.ContextNotFound);
        if (await _queryRepository.AnyAsync(q => q.DatabaseContextId == contextId && q.Code == code))
        {
            throw new BusinessException(SupportalErrorCodes.QueryCodeAlreadyExists).WithData("code", code);
        }

        return new PredefinedQuery(GuidGenerator.Create(), contextId, code, name, kind);
    }

    /// <summary>
    /// Approves a version. For production contexts and for every modification query the reviewer must not be the author
    /// (four-eyes principle). Non-production read-only queries may be self-approved by a query manager.
    /// </summary>
    public virtual async Task ApproveVersionAsync(PredefinedQuery query, int versionNumber, string? comment)
    {
        var context = await _contextRepository.GetAsync(query.DatabaseContextId);
        var version = query.GetVersion(versionNumber);
        var reviewerId = CurrentUser.GetId();

        var fourEyes = context.IsProduction || query.Kind == QueryKind.Modification;
        if (fourEyes && version.CreatorId == reviewerId)
        {
            throw new BusinessException(SupportalErrorCodes.QueryCannotApproveOwnVersion);
        }

        if (fourEyes && version.Status != QueryVersionStatus.PendingApproval)
        {
            throw new BusinessException(SupportalErrorCodes.QueryVersionNotApprovable).WithData("status", version.Status);
        }

        query.ApproveVersion(versionNumber, reviewerId, CurrentUser.UserName, comment, Clock.Now);
    }

    public virtual Task RejectVersionAsync(PredefinedQuery query, int versionNumber, string? comment)
    {
        query.RejectVersion(versionNumber, CurrentUser.GetId(), CurrentUser.UserName, comment, Clock.Now);
        return Task.CompletedTask;
    }
}
