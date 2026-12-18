using System.Text.RegularExpressions;
using Supportal.Corrections;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Settings;
using Volo.Abp.Timing;

namespace Supportal.Safety;

/// <summary>Every write must reference an incident/ticket matching the configured format.</summary>
public class IncidentReferenceValidator : ITransientDependency
{
    private readonly ISettingProvider _settingProvider;
    private readonly IRepository<SupportIncidentReference, Guid> _repository;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IClock _clock;

    public IncidentReferenceValidator(
        ISettingProvider settingProvider,
        IRepository<SupportIncidentReference, Guid> repository,
        IGuidGenerator guidGenerator,
        IClock clock)
    {
        _settingProvider = settingProvider;
        _repository = repository;
        _guidGenerator = guidGenerator;
        _clock = clock;
    }

    public virtual async Task<string> ValidateAsync(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            throw new BusinessException(SupportalErrorCodes.IncidentReferenceRequired);
        }

        reference = reference.Trim().ToUpperInvariant();
        var pattern = await _settingProvider.GetOrNullAsync(SupportalSettingNames.IncidentReferenceRegex)
                      ?? CorrectionConsts.DefaultIncidentReferenceRegex;
        if (reference.Length > CorrectionConsts.MaxIncidentReferenceLength ||
            !Regex.IsMatch(reference, pattern, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(200)))
        {
            throw new BusinessException(SupportalErrorCodes.IncidentReferenceInvalid).WithData("reference", reference);
        }

        return reference;
    }

    public virtual async Task TrackUsageAsync(string reference)
    {
        var existing = await _repository.FirstOrDefaultAsync(x => x.Reference == reference);
        if (existing == null)
        {
            existing = new SupportIncidentReference(_guidGenerator.Create(), reference, _clock.Now);
            existing.MarkUsed(_clock.Now);
            await _repository.InsertAsync(existing);
        }
        else
        {
            existing.MarkUsed(_clock.Now);
            await _repository.UpdateAsync(existing);
        }
    }
}
