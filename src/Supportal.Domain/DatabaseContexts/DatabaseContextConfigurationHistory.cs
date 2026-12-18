using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Supportal.DatabaseContexts;

/// <summary>Immutable snapshot written on every configuration change of a database context.</summary>
public class DatabaseContextConfigurationHistory : CreationAuditedEntity<Guid>
{
    public Guid DatabaseContextId { get; private set; }
    public int ConfigurationVersion { get; private set; }
    public DatabaseContextChangeType ChangeType { get; private set; }
    public string? ChangedByUserName { get; private set; }

    /// <summary>JSON snapshot of the non-secret configuration (secret <em>references</em> only, never values).</summary>
    public string SnapshotJson { get; private set; } = default!;
    public string? Comment { get; private set; }

    protected DatabaseContextConfigurationHistory()
    {
    }

    public DatabaseContextConfigurationHistory(
        Guid id,
        Guid databaseContextId,
        int configurationVersion,
        DatabaseContextChangeType changeType,
        string? changedByUserName,
        string snapshotJson,
        string? comment) : base(id)
    {
        DatabaseContextId = databaseContextId;
        ConfigurationVersion = configurationVersion;
        ChangeType = changeType;
        ChangedByUserName = changedByUserName;
        SnapshotJson = snapshotJson;
        Comment = comment?.Length > 1024 ? comment[..1024] : comment;
    }
}
