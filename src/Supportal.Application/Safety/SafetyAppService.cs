using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Supportal.Corrections;
using Supportal.Permissions;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;

namespace Supportal.Safety;

[Authorize(SupportalPermissions.Configuration.Safety)]
public class SafetyAppService : SupportalAppService, ISafetyAppService
{
    private readonly ISettingManager _settingManager;

    public SafetyAppService(ISettingManager settingManager)
    {
        _settingManager = settingManager;
    }

    public virtual async Task<SafetySettingsDto> GetAsync() => new()
    {
        EmergencyReadOnly = await SettingProvider.IsTrueAsync(SupportalSettingNames.EmergencyReadOnly),
        WritesEnabled = await SettingProvider.IsTrueAsync(SupportalSettingNames.WritesEnabled),
        IncidentReferenceRegex = await SettingProvider.GetOrNullAsync(SupportalSettingNames.IncidentReferenceRegex) ?? CorrectionConsts.DefaultIncidentReferenceRegex,
        GlobalMaxAffectedRecords = await SettingProvider.GetAsync(SupportalSettingNames.GlobalMaxAffectedRecords, 100)
    };

    public virtual async Task<SafetySettingsDto> UpdateAsync(SafetySettingsDto input)
    {
        try
        {
            _ = new Regex(input.IncidentReferenceRegex, RegexOptions.None, TimeSpan.FromMilliseconds(100));
        }
        catch (ArgumentException)
        {
            throw new BusinessException(SupportalErrorCodes.IncidentReferenceInvalid).WithData("reference", input.IncidentReferenceRegex);
        }

        await _settingManager.SetGlobalAsync(SupportalSettingNames.EmergencyReadOnly, input.EmergencyReadOnly.ToString().ToLowerInvariant());
        await _settingManager.SetGlobalAsync(SupportalSettingNames.WritesEnabled, input.WritesEnabled.ToString().ToLowerInvariant());
        await _settingManager.SetGlobalAsync(SupportalSettingNames.IncidentReferenceRegex, input.IncidentReferenceRegex);
        await _settingManager.SetGlobalAsync(SupportalSettingNames.GlobalMaxAffectedRecords, input.GlobalMaxAffectedRecords.ToString());
        Logger.LogWarning("Safety settings changed by {User}: EmergencyReadOnly={ReadOnly}, WritesEnabled={Writes}",
            CurrentUser.UserName, input.EmergencyReadOnly, input.WritesEnabled);
        return await GetAsync();
    }
}

[Authorize(SupportalPermissions.Configuration.RiskPolicies)]
public class RiskPolicyAppService : SupportalAppService, IRiskPolicyAppService
{
    private readonly IRepository<OperationRiskPolicy, Guid> _repository;

    public RiskPolicyAppService(IRepository<OperationRiskPolicy, Guid> repository)
    {
        _repository = repository;
    }

    public virtual async Task<ListResultDto<OperationRiskPolicyDto>> GetListAsync()
    {
        var items = await _repository.GetListAsync();
        return new ListResultDto<OperationRiskPolicyDto>(items.Select(ToDto).ToList());
    }

    public virtual async Task<OperationRiskPolicyDto> CreateAsync(CreateUpdateOperationRiskPolicyDto input)
    {
        var policy = new OperationRiskPolicy(GuidGenerator.Create(), input.Operation, input.MinimumRiskLevel, input.DatabaseContextId, input.Environment);
        policy.Update(input.MinimumRiskLevel, input.MaxAffectedRecords, input.IsEnabled, input.Description);
        await _repository.InsertAsync(policy, autoSave: true);
        return ToDto(policy);
    }

    public virtual async Task<OperationRiskPolicyDto> UpdateAsync(Guid id, CreateUpdateOperationRiskPolicyDto input)
    {
        var policy = await _repository.GetAsync(id);
        policy.Update(input.MinimumRiskLevel, input.MaxAffectedRecords, input.IsEnabled, input.Description);
        await _repository.UpdateAsync(policy, autoSave: true);
        return ToDto(policy);
    }

    public virtual Task DeleteAsync(Guid id) => _repository.DeleteAsync(id);

    private static OperationRiskPolicyDto ToDto(OperationRiskPolicy p) => new()
    {
        Id = p.Id,
        DatabaseContextId = p.DatabaseContextId,
        Environment = p.Environment,
        Operation = p.Operation,
        MinimumRiskLevel = p.MinimumRiskLevel,
        MaxAffectedRecords = p.MaxAffectedRecords,
        IsEnabled = p.IsEnabled,
        Description = p.Description
    };
}
