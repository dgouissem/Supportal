using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Supportal.Corrections;

/// <summary>Incident/ticket references seen by Supportal, so every write can be traced back to a support case.</summary>
public class SupportIncidentReference : CreationAuditedAggregateRoot<Guid>
{
    public string Reference { get; private set; } = default!;
    public string? Title { get; private set; }
    public int UsageCount { get; private set; }
    public DateTime LastUsedTime { get; private set; }

    protected SupportIncidentReference()
    {
    }

    public SupportIncidentReference(Guid id, string reference, DateTime now) : base(id)
    {
        Reference = Check.NotNullOrWhiteSpace(reference, nameof(reference), CorrectionConsts.MaxIncidentReferenceLength).ToUpperInvariant();
        LastUsedTime = now;
    }

    public void MarkUsed(DateTime now)
    {
        UsageCount++;
        LastUsedTime = now;
    }

    public void SetTitle(string? title) => Title = title?.Length > 512 ? title[..512] : title;
}
