using Microsoft.AspNetCore.Authorization;
using Supportal.Permissions;
using Supportal.TargetDatabases;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace Supportal.Corrections;

[Authorize(SupportalPermissions.DataCorrection.Approve)]
public class ApprovalAppService : SupportalAppService, IApprovalAppService
{
    private readonly IRepository<DataCorrectionRequest, Guid> _repository;
    private readonly DataCorrectionManager _manager;
    private readonly IDatabasePermissionValidator _permissionValidator;

    public ApprovalAppService(
        IRepository<DataCorrectionRequest, Guid> repository,
        DataCorrectionManager manager,
        IDatabasePermissionValidator permissionValidator)
    {
        _repository = repository;
        _manager = manager;
        _permissionValidator = permissionValidator;
    }

    public virtual async Task<PagedResultDto<DataCorrectionRequestDto>> GetPendingListAsync(GetCorrectionsInput input)
    {
        var contextIds = await GetApprovableContextIdsAsync();
        var userId = CurrentUser.Id;
        var query = (await _repository.WithDetailsAsync())
            .Where(r => r.Status == CorrectionStatus.PendingApproval && contextIds.Contains(r.DatabaseContextId) && r.RequesterId != userId)
            .WhereIf(input.DatabaseContextId.HasValue, r => r.DatabaseContextId == input.DatabaseContextId);
        return await PageAsync(query, input);
    }

    public virtual async Task<DataCorrectionRequestDto> ApproveAsync(Guid id, ReviewCorrectionInput input)
    {
        var request = await _repository.GetAsync(id);
        await _manager.ApproveAsync(request, input.Comment);
        await _repository.UpdateAsync(request, autoSave: true);
        return await ToDtoAsync(request);
    }

    public virtual async Task<DataCorrectionRequestDto> RejectAsync(Guid id, ReviewCorrectionInput input)
    {
        var request = await _repository.GetAsync(id);
        await _manager.RejectAsync(request, input.Comment);
        await _repository.UpdateAsync(request, autoSave: true);
        return await ToDtoAsync(request);
    }

    public virtual async Task<PagedResultDto<DataCorrectionRequestDto>> GetHistoryAsync(GetCorrectionsInput input)
    {
        var contextIds = await GetApprovableContextIdsAsync();
        var query = (await _repository.WithDetailsAsync())
            .Where(r => contextIds.Contains(r.DatabaseContextId) && r.RequiresApproval && r.Approvals.Any())
            .WhereIf(input.DatabaseContextId.HasValue, r => r.DatabaseContextId == input.DatabaseContextId)
            .WhereIf(input.Status.HasValue, r => r.Status == input.Status);
        return await PageAsync(query, input);
    }

    private async Task<List<Guid>> GetApprovableContextIdsAsync()
    {
        var result = new List<Guid>();
        foreach (var id in await _permissionValidator.GetAccessibleContextIdsAsync())
        {
            if ((await _permissionValidator.GetAccessAsync(id)).CanApprove)
            {
                result.Add(id);
            }
        }

        return result;
    }

    private async Task<PagedResultDto<DataCorrectionRequestDto>> PageAsync(IQueryable<DataCorrectionRequest> query, GetCorrectionsInput input)
    {
        var total = await AsyncExecuter.CountAsync(query);
        var items = await AsyncExecuter.ToListAsync(query.OrderByDescending(r => r.CreationTime).Skip(input.SkipCount).Take(input.MaxResultCount));
        var result = new List<DataCorrectionRequestDto>();
        foreach (var item in items)
        {
            result.Add(await ToDtoAsync(item));
        }

        return new PagedResultDto<DataCorrectionRequestDto>(total, result);
    }

    private async Task<DataCorrectionRequestDto> ToDtoAsync(DataCorrectionRequest request)
    {
        var access = await _permissionValidator.GetAccessAsync(request.DatabaseContextId);
        var canSeeSensitive = access.CanViewSensitive && await AuthorizationService.IsGrantedAsync(SupportalPermissions.Records.ViewSensitive);
        return request.ToDto(canSeeSensitive);
    }
}
