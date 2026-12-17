using Microsoft.AspNetCore.Authorization;
using Supportal.DatabaseContexts;
using Supportal.Permissions;
using Supportal.TargetDatabases;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace Supportal.Corrections;

[Authorize(SupportalPermissions.DataCorrection.Default)]
public class DataCorrectionAppService : SupportalAppService, IDataCorrectionAppService
{
    private readonly IRepository<DataCorrectionRequest, Guid> _repository;
    private readonly IRepository<DatabaseContext, Guid> _contextRepository;
    private readonly DataCorrectionManager _manager;
    private readonly IDatabasePermissionValidator _permissionValidator;

    public DataCorrectionAppService(
        IRepository<DataCorrectionRequest, Guid> repository,
        IRepository<DatabaseContext, Guid> contextRepository,
        DataCorrectionManager manager,
        IDatabasePermissionValidator permissionValidator)
    {
        _repository = repository;
        _contextRepository = contextRepository;
        _manager = manager;
        _permissionValidator = permissionValidator;
    }

    public virtual async Task<CorrectionPreviewDto> PrepareRecordChangeAsync(Guid contextId, PrepareRecordChangeInput input)
    {
        var prepared = await _manager.PrepareRecordChangeAsync(contextId, input.TableId, input.Operation, input.Key, input.Values,
            input.IncidentReference, input.Justification);
        await _repository.InsertAsync(prepared.Request, autoSave: true);
        return await ToPreviewAsync(prepared);
    }

    public virtual async Task<CorrectionPreviewDto> PrepareQueryExecutionAsync(Guid contextId, PrepareQueryExecutionInput input)
    {
        var prepared = await _manager.PrepareQueryExecutionAsync(contextId, input.QueryId, input.Parameters, input.IncidentReference, input.Justification);
        await _repository.InsertAsync(prepared.Request, autoSave: true);
        return await ToPreviewAsync(prepared);
    }

    /// <summary>
    /// Classifies and submits a prepared request. Low/medium risk (with the required confirmation) runs immediately;
    /// high risk waits for another user's approval.
    /// </summary>
    [UnitOfWork(isTransactional: false)]
    public virtual async Task<DataCorrectionRequestDto> SubmitAsync(Guid id, SubmitCorrectionInput input)
    {
        var request = await GetOwnRequestAsync(id);
        var context = await _contextRepository.GetAsync(request.DatabaseContextId);
        var risk = await _manager.AssessAsync(request);

        if (!risk.RequiresApproval)
        {
            EnsureConfirmed(context, risk.RequiresConfirmation, input.Confirmed, input.ConfirmationCode);
        }

        await _manager.SubmitAsync(request, risk);

        await _repository.UpdateAsync(request, autoSave: true);

        if (!risk.RequiresApproval && input.ExecuteImmediately)
        {
            request = await _manager.ExecuteAsync(request.Id);
        }

        return await ToDtoAsync(request);
    }

    /// <summary>Runs an approved request. Production requests need the context code typed again.</summary>
    [UnitOfWork(isTransactional: false)]
    public virtual async Task<DataCorrectionRequestDto> ExecuteAsync(Guid id, ExecuteCorrectionInput input)
    {
        var request = await GetOwnRequestAsync(id);
        var context = await _contextRepository.GetAsync(request.DatabaseContextId);
        EnsureConfirmed(context, request.RiskLevel >= Metadata.RiskLevel.Medium || context.IsProduction, input.Confirmed, input.ConfirmationCode);
        request = await _manager.ExecuteAsync(request.Id);
        return await ToDtoAsync(request);
    }

    public virtual async Task<DataCorrectionRequestDto> CancelAsync(Guid id)
    {
        var request = await GetOwnRequestAsync(id);
        request.Cancel(CurrentUser.GetId());
        await _repository.UpdateAsync(request, autoSave: true);
        return await ToDtoAsync(request);
    }

    public virtual async Task<DataCorrectionRequestDto> GetAsync(Guid id)
    {
        var request = await _repository.GetAsync(id);
        var access = await _permissionValidator.GetAccessAsync(request.DatabaseContextId);
        if (request.RequesterId != CurrentUser.Id && !access.HasAccess)
        {
            throw new BusinessException(SupportalErrorCodes.ContextAccessDenied);
        }

        return await ToDtoAsync(request);
    }

    public virtual async Task<PagedResultDto<DataCorrectionRequestDto>> GetListAsync(GetCorrectionsInput input)
    {
        var accessible = await _permissionValidator.GetAccessibleContextIdsAsync();
        var userId = CurrentUser.Id;
        var query = (await _repository.WithDetailsAsync())
            .Where(r => r.RequesterId == userId || accessible.Contains(r.DatabaseContextId))
            .WhereIf(input.OnlyMine, r => r.RequesterId == userId)
            .WhereIf(input.DatabaseContextId.HasValue, r => r.DatabaseContextId == input.DatabaseContextId)
            .WhereIf(input.Status.HasValue, r => r.Status == input.Status)
            .WhereIf(!input.IncidentReference.IsNullOrWhiteSpace(), r => r.IncidentReference == input.IncidentReference!.ToUpper());

        var total = await AsyncExecuter.CountAsync(query);
        var items = await AsyncExecuter.ToListAsync(query.OrderByDescending(r => r.CreationTime).Skip(input.SkipCount).Take(input.MaxResultCount));
        var result = new List<DataCorrectionRequestDto>();
        foreach (var item in items)
        {
            result.Add(await ToDtoAsync(item));
        }

        return new PagedResultDto<DataCorrectionRequestDto>(total, result);
    }

    private async Task<DataCorrectionRequest> GetOwnRequestAsync(Guid id)
    {
        var request = await _repository.GetAsync(id);
        if (request.RequesterId != CurrentUser.Id)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionNotOwner);
        }

        return request;
    }

    private static void EnsureConfirmed(DatabaseContext context, bool required, bool confirmed, string? code)
    {
        if (!required && !context.IsProduction)
        {
            return;
        }

        if (!confirmed)
        {
            throw new BusinessException(SupportalErrorCodes.ConfirmationRequired);
        }

        if (context.IsProduction && !string.Equals(code?.Trim(), context.Code, StringComparison.Ordinal))
        {
            throw new BusinessException(SupportalErrorCodes.ConfirmationRequired);
        }
    }

    private async Task<CorrectionPreviewDto> ToPreviewAsync(PreparedCorrection prepared)
    {
        var context = await _contextRepository.GetAsync(prepared.Request.DatabaseContextId);
        return new CorrectionPreviewDto
        {
            Request = await ToDtoAsync(prepared.Request),
            RiskLevel = prepared.Risk.RiskLevel,
            RequiresApproval = prepared.Risk.RequiresApproval,
            RequiresConfirmation = prepared.Risk.RequiresConfirmation,
            MaxAffectedRecords = prepared.Risk.MaxAffectedRecords,
            ConfirmationCode = context.IsProduction ? context.Code : null
        };
    }

    private async Task<DataCorrectionRequestDto> ToDtoAsync(DataCorrectionRequest request)
    {
        var access = await _permissionValidator.GetAccessAsync(request.DatabaseContextId);
        var canSeeSensitive = access.CanViewSensitive && await AuthorizationService.IsGrantedAsync(SupportalPermissions.Records.ViewSensitive);
        return request.ToDto(canSeeSensitive);
    }
}
