using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Supportal.DatabaseContexts;

namespace Supportal.Metadata;

/// <summary>
/// Optional per-table restriction. When a table has any rows here, a user needs a matching row
/// (by user id or one of their roles) that allows the operation, on top of the context grant.
/// </summary>
public class TableOperationPermission : Entity<Guid>
{
    public Guid AuthorizedTableId { get; private set; }
    public string ProviderName { get; private set; } = default!;
    public string ProviderKey { get; private set; } = default!;
    public TableOperations AllowedOperations { get; private set; }

    protected TableOperationPermission()
    {
    }

    internal TableOperationPermission(Guid id, Guid authorizedTableId, string providerName, string providerKey, TableOperations allowedOperations)
        : base(id)
    {
        if (providerName != PermissionGrantProviderNames.User && providerName != PermissionGrantProviderNames.Role)
        {
            throw new ArgumentException("Provider name must be U or R.", nameof(providerName));
        }

        AuthorizedTableId = authorizedTableId;
        ProviderName = providerName;
        ProviderKey = Check.NotNullOrWhiteSpace(providerKey, nameof(providerKey), 256);
        AllowedOperations = allowedOperations;
    }

    internal void SetOperations(TableOperations operations) => AllowedOperations = operations;
}
