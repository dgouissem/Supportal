using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace Supportal.DatabaseContexts;

/// <summary>
/// A pointer to a connection secret in a vault (for example <c>kv:customer-portal-prod-read</c>).
/// The secret value is resolved at runtime by <c>IDatabaseSecretProvider</c>, so rotating it needs no code or config change.
/// </summary>
public class DatabaseConnectionSecretReference : Entity<Guid>
{
    public Guid DatabaseContextId { get; private set; }
    public SecretPurpose Purpose { get; private set; }
    public string SecretName { get; private set; } = default!;
    public DateTime? LastChangedTime { get; private set; }

    protected DatabaseConnectionSecretReference()
    {
    }

    internal DatabaseConnectionSecretReference(Guid databaseContextId, SecretPurpose purpose, string secretName)
        : base(Guid.NewGuid())
    {
        DatabaseContextId = databaseContextId;
        Purpose = purpose;
        ChangeSecretName(secretName);
    }

    internal void ChangeSecretName(string secretName)
    {
        SecretName = Check.NotNullOrWhiteSpace(secretName, nameof(secretName), DatabaseContextConsts.MaxSecretReferenceLength);
        LastChangedTime = DateTime.UtcNow;
    }
}
