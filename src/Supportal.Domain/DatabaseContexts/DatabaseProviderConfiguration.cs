using Volo.Abp.Domain.Entities.Auditing;

namespace Supportal.DatabaseContexts;

/// <summary>
/// Administrative switch for each provider. A provider can only be used when an adapter is implemented,
/// the admin enabled it, and (for production contexts) it is flagged as security-tested.
/// </summary>
public class DatabaseProviderConfiguration : AuditedAggregateRoot<Guid>
{
    public DatabaseProviderType ProviderType { get; private set; }
    public bool IsEnabled { get; private set; }
    public bool IsSecurityTested { get; private set; }
    public string? Notes { get; private set; }

    protected DatabaseProviderConfiguration()
    {
    }

    public DatabaseProviderConfiguration(Guid id, DatabaseProviderType providerType, bool isEnabled, bool isSecurityTested)
        : base(id)
    {
        ProviderType = providerType;
        IsEnabled = isEnabled;
        IsSecurityTested = isSecurityTested;
    }

    public void Update(bool isEnabled, bool isSecurityTested, string? notes)
    {
        IsEnabled = isEnabled;
        IsSecurityTested = isSecurityTested;
        Notes = notes?.Length > 1024 ? notes[..1024] : notes;
    }
}
