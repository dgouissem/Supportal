using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Supportal.Metadata;

namespace Supportal.DatabaseContexts;

/// <summary>
/// Grants a user or role access to one database context. Access to one context never implies access to another.
/// Global ABP permissions (for example Supportal.Records.Update) are still required in addition to this grant.
/// </summary>
public class DatabaseContextPermission : AuditedAggregateRoot<Guid>
{
    public Guid DatabaseContextId { get; private set; }

    /// <summary>"U" for a user id, "R" for a role name.</summary>
    public string ProviderName { get; private set; } = default!;
    public string ProviderKey { get; private set; } = default!;

    public TableOperations AllowedOperations { get; private set; }
    public bool CanExecuteQueries { get; private set; }
    public bool CanExportResults { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanViewSensitiveData { get; private set; }

    protected DatabaseContextPermission()
    {
    }

    public DatabaseContextPermission(Guid id, Guid databaseContextId, string providerName, string providerKey) : base(id)
    {
        if (providerName != PermissionGrantProviderNames.User && providerName != PermissionGrantProviderNames.Role)
        {
            throw new ArgumentException("Provider name must be U or R.", nameof(providerName));
        }

        DatabaseContextId = databaseContextId;
        ProviderName = providerName;
        ProviderKey = Check.NotNullOrWhiteSpace(providerKey, nameof(providerKey), 256);
        AllowedOperations = TableOperations.View;
    }

    public void Update(TableOperations allowedOperations, bool canExecuteQueries, bool canExportResults, bool canApprove, bool canViewSensitiveData)
    {
        AllowedOperations = allowedOperations;
        CanExecuteQueries = canExecuteQueries;
        CanExportResults = canExportResults;
        CanApprove = canApprove;
        CanViewSensitiveData = canViewSensitiveData;
    }
}
