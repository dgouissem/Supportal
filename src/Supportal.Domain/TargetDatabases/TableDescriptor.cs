using Supportal.Metadata;

namespace Supportal.TargetDatabases;

/// <summary>Allowlisted column as seen by the infrastructure layer.</summary>
public sealed record ColumnDescriptor(
    string Name,
    ColumnDataKind DataKind,
    bool IsPrimaryKey,
    int PrimaryKeyOrder,
    bool IsNullable,
    bool IsIdentity,
    bool IsConcurrencyToken);

/// <summary>
/// Immutable view of an <see cref="AuthorizedTable"/> restricted to columns the caller may touch.
/// The record manager can only reference identifiers that appear here.
/// </summary>
public sealed class TableDescriptor
{
    public string SchemaName { get; }
    public string TableName { get; }
    public IReadOnlyList<ColumnDescriptor> Columns { get; }
    public IReadOnlyList<ColumnDescriptor> PrimaryKey { get; }
    public string? DefaultSortColumn { get; }

    public TableDescriptor(string schemaName, string tableName, IEnumerable<ColumnDescriptor> columns, string? defaultSortColumn)
    {
        SchemaName = SqlIdentifier.Ensure(schemaName, nameof(schemaName));
        TableName = SqlIdentifier.Ensure(tableName, nameof(tableName));
        Columns = columns.ToList();
        foreach (var column in Columns)
        {
            SqlIdentifier.Ensure(column.Name, nameof(columns));
        }

        PrimaryKey = Columns.Where(c => c.IsPrimaryKey).OrderBy(c => c.PrimaryKeyOrder).ToList();
        DefaultSortColumn = defaultSortColumn;
    }

    public ColumnDescriptor GetColumn(string name) =>
        Columns.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new Volo.Abp.BusinessException(SupportalErrorCodes.ColumnNotAuthorized).WithData("column", name);

    /// <summary>
    /// Builds a descriptor for reading: visible columns plus primary key columns (keys identify records even if hidden).
    /// </summary>
    public static TableDescriptor ForRead(AuthorizedTable table)
    {
        var columns = table.Columns
            .Where(c => c.IsVisible || c.IsPrimaryKey || c.IsConcurrencyToken)
            .OrderBy(c => c.Ordinal)
            .Select(ToDescriptor);
        return new TableDescriptor(table.SchemaName, table.TableName, columns, table.DefaultSortColumn);
    }

    /// <summary>Descriptor including every configured column, used for writes where the domain already filtered values.</summary>
    public static TableDescriptor ForWrite(AuthorizedTable table)
    {
        return new TableDescriptor(table.SchemaName, table.TableName, table.Columns.OrderBy(c => c.Ordinal).Select(ToDescriptor), table.DefaultSortColumn);
    }

    private static ColumnDescriptor ToDescriptor(AuthorizedColumn c) =>
        new(c.ColumnName, c.DataKind, c.IsPrimaryKey, c.PrimaryKeyOrder, c.IsNullable, c.IsIdentity, c.IsConcurrencyToken);
}
