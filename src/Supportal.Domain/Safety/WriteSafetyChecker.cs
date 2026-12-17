using Supportal.DatabaseContexts;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Settings;

namespace Supportal.Safety;

/// <summary>Evaluates the emergency read-only flag and the global/per-context write kill switches.</summary>
public class WriteSafetyChecker : ITransientDependency
{
    private readonly ISettingProvider _settingProvider;

    public WriteSafetyChecker(ISettingProvider settingProvider)
    {
        _settingProvider = settingProvider;
    }

    public virtual async Task<bool> IsEmergencyReadOnlyAsync() =>
        await _settingProvider.IsTrueAsync(SupportalSettingNames.EmergencyReadOnly);

    public virtual async Task<bool> AreWritesEnabledAsync() =>
        await _settingProvider.IsTrueAsync(SupportalSettingNames.WritesEnabled);

    public virtual async Task<int> GetGlobalMaxAffectedRecordsAsync()
    {
        var value = await _settingProvider.GetAsync(SupportalSettingNames.GlobalMaxAffectedRecords, 100);
        return value <= 0 ? 1 : value;
    }

    public virtual async Task EnsureWritesAllowedAsync(DatabaseContext context)
    {
        if (await IsEmergencyReadOnlyAsync())
        {
            throw new BusinessException(SupportalErrorCodes.EmergencyReadOnly);
        }

        if (!await AreWritesEnabledAsync())
        {
            throw new BusinessException(SupportalErrorCodes.WritesDisabledGlobally);
        }

        if (context.IsWriteDisabled)
        {
            throw new BusinessException(SupportalErrorCodes.WritesDisabledForContext).WithData("code", context.Code);
        }
    }
}
