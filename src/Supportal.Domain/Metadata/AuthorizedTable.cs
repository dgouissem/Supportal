using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Supportal.Metadata;

/// <summary>
/// A table or view explicitly approved for one database context, with its column allowlist and allowed operations.
/// Discovery never creates an enabled table: imported tables start disabled with all columns hidden.
/// </summary>
public class AuthorizedTable : FullAuditedAggregateRoot<Guid>
{
    public Guid DatabaseContextId { get; private set; }
    public Guid AuthorizedSchemaId { get; private set; }
    public string SchemaName { get; private set; } = default!;
    public string TableName { get; private set; } = default!;
    public DatabaseObjectType ObjectType { get; private set; }
    public string DisplayName { get; private set; } = default!;
    public string? Description { get; private set; }
    public bool IsEnabled { get; private set; }
    public TableOperations AllowedOperations { get; private set; }
    public RiskLevel RiskLevel { get; private set; }
    public int MaxResultCount { get; private set; }

    /// <summary>Max rows a single write may touch. Single-record operations require exactly one.</summary>
    public int MaxAffectedRecords { get; private set; }

    /// <summary>Forces approval for every write on this table, whatever the computed risk.</summary>
    public bool AlwaysRequireApproval { get; private set; }

    /// <summary>Default sort column (must be a sortable column).</summary>
    public string? DefaultSortColumn { get; private set; }

    public ICollection<AuthorizedColumn> Columns { get; private set; } = new List<AuthorizedColumn>();
    public ICollection<TableOperationPermission> OperationPermissions { get; private set; } = new List<TableOperationPermission>();

    protected AuthorizedTable()
    {
    }

    public AuthorizedTable(
        Guid id,
        Guid databaseContextId,
        Guid authorizedSchemaId,
        string schemaName,
        string tableName,
        DatabaseObjectType objectType) : base(id)
    {
        DatabaseContextId = databaseContextId;
        AuthorizedSchemaId = authorizedSchemaId;
        SchemaName = SqlIdentifier.Ensure(schemaName, nameof(schemaName));
        TableName = SqlIdentifier.Ensure(tableName, nameof(tableName));
        ObjectType = objectType;
        DisplayName = tableName;
        IsEnabled = false;
        AllowedOperations = TableOperations.View;
        RiskLevel = RiskLevel.Medium;
        MaxResultCount = 500;
        MaxAffectedRecords = 1;
    }

    public string QualifiedName => $"{SchemaName}.{TableName}";

    public IReadOnlyList<AuthorizedColumn> PrimaryKeyColumns =>
        Columns.Where(c => c.IsPrimaryKey).OrderBy(c => c.PrimaryKeyOrder).ToList();

    public IReadOnlyList<AuthorizedColumn> VisibleColumns =>
        Columns.Where(c => c.IsVisible).OrderBy(c => c.Ordinal).ToList();

    public AuthorizedColumn? FindColumn(string columnName) =>
        Columns.FirstOrDefault(c => string.Equals(c.ColumnName, columnName, StringComparison.OrdinalIgnoreCase));

    public bool Allows(RecordOperation operation) => (AllowedOperations & operation.ToFlag()) != 0;

    public void Configure(
        string displayName,
        string? description,
        bool isEnabled,
        TableOperations allowedOperations,
        RiskLevel riskLevel,
        int maxResultCount,
        int maxAffectedRecords,
        bool alwaysRequireApproval,
        string? defaultSortColumn)
    {
        DisplayName = Check.NotNullOrWhiteSpace(displayName, nameof(displayName), MetadataConsts.MaxDisplayNameLength);
        Description = Check.Length(description, nameof(description), MetadataConsts.MaxDescriptionLength);

        if (ObjectType == DatabaseObjectType.View)
        {
            // Views are always read-only in Supportal.
            allowedOperations &= TableOperations.View;
        }

        if ((allowedOperations & (TableOperations.Update | TableOperations.Delete)) != 0 && PrimaryKeyColumns.Count == 0)
        {
            throw new BusinessException(SupportalErrorCodes.PrimaryKeyRequired).WithData("table", QualifiedName);
        }

        if (!string.IsNullOrWhiteSpace(defaultSortColumn))
        {
            var column = FindColumn(defaultSortColumn);
            if (column == null || !column.IsSortable)
            {
                throw new BusinessException(SupportalErrorCodes.ColumnNotAuthorized).WithData("column", defaultSortColumn);
            }

            defaultSortColumn = column.ColumnName;
        }

        IsEnabled = isEnabled;
        AllowedOperations = allowedOperations;
        RiskLevel = riskLevel;
        MaxResultCount = Check.Range(maxResultCount, nameof(maxResultCount), 1, MetadataConsts.MaxDefaultMaxResultCount);
        MaxAffectedRecords = Check.Range(maxAffectedRecords, nameof(maxAffectedRecords), 1, 10_000);
        AlwaysRequireApproval = alwaysRequireApproval;
        DefaultSortColumn = string.IsNullOrWhiteSpace(defaultSortColumn) ? null : defaultSortColumn;
    }

    /// <summary>Adds or refreshes a column from discovered metadata. Existing access configuration is preserved.</summary>
    public AuthorizedColumn UpsertColumn(
        Guid newId,
        string columnName,
        string dataType,
        ColumnDataKind dataKind,
        int? maxLength,
        bool isNullable,
        bool isIdentity,
        bool isComputed,
        int ordinal)
    {
        var column = FindColumn(columnName);
        if (column == null)
        {
            column = new AuthorizedColumn(newId, Id, columnName, dataType, dataKind, isNullable, ordinal);
            Columns.Add(column);
        }

        column.SetStructure(dataType, dataKind, maxLength, isNullable, isIdentity, isComputed, ordinal);
        return column;
    }

    public void SetPrimaryKey(IReadOnlyList<string> keyColumns)
    {
        foreach (var column in Columns)
        {
            var index = keyColumns.ToList().FindIndex(k => string.Equals(k, column.ColumnName, StringComparison.OrdinalIgnoreCase));
            column.SetPrimaryKey(index >= 0, index + 1);
        }

        if (keyColumns.Any(k => FindColumn(k) == null))
        {
            throw new BusinessException(SupportalErrorCodes.ColumnNotAuthorized).WithData("column", string.Join(",", keyColumns));
        }
    }

    public void RemoveColumn(string columnName)
    {
        var column = FindColumn(columnName);
        if (column != null)
        {
            Columns.Remove(column);
        }
    }

    public void SetOperationPermission(Guid newId, string providerName, string providerKey, TableOperations operations)
    {
        var existing = OperationPermissions.FirstOrDefault(p => p.ProviderName == providerName && p.ProviderKey == providerKey);
        if (operations == TableOperations.None)
        {
            if (existing != null)
            {
                OperationPermissions.Remove(existing);
            }

            return;
        }

        if (existing == null)
        {
            OperationPermissions.Add(new TableOperationPermission(newId, Id, providerName, providerKey, operations));
        }
        else
        {
            existing.SetOperations(operations);
        }
    }
}
