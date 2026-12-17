using Supportal.Metadata;

namespace Supportal.TargetDatabases;

public sealed record RecordFilter(string Column, FilterOperator Operator, object? Value);

public sealed class RecordQuery
{
    public IReadOnlyList<string> SelectColumns { get; init; } = Array.Empty<string>();
    public IReadOnlyList<RecordFilter> Filters { get; init; } = Array.Empty<RecordFilter>();

    /// <summary>Free-text search applied as OR LIKE across <see cref="SearchColumns"/>.</summary>
    public string? SearchText { get; init; }
    public IReadOnlyList<string> SearchColumns { get; init; } = Array.Empty<string>();
    public string? SortColumn { get; init; }
    public bool SortDescending { get; init; }
    public int Skip { get; init; }
    public int Take { get; init; } = 25;
    public bool IncludeTotalCount { get; init; } = true;
}

public sealed class TabularResult
{
    public IReadOnlyList<string> Columns { get; init; } = Array.Empty<string>();
    public IReadOnlyList<object?[]> Rows { get; init; } = Array.Empty<object?[]>();
    public bool Truncated { get; init; }
    public long? TotalCount { get; init; }
    public long ElapsedMilliseconds { get; init; }
}

/// <summary>Primary key values, ordered as the table's key columns.</summary>
public sealed class RecordKey
{
    public IReadOnlyDictionary<string, object?> Values { get; }

    public RecordKey(IReadOnlyDictionary<string, object?> values)
    {
        Values = values;
    }
}

public sealed record QueryCommand(
    string? SqlText,
    string? StoredProcedureName,
    IReadOnlyDictionary<string, object?> Parameters,
    int TimeoutSeconds);

public sealed record ConnectionTestResult(bool Success, long ElapsedMilliseconds, string Message, string? ServerVersion);

public sealed record DiscoveredColumn(
    string Name,
    string DataType,
    ColumnDataKind DataKind,
    int? MaxLength,
    bool IsNullable,
    bool IsIdentity,
    bool IsComputed,
    int Ordinal);

public sealed record DiscoveredForeignKey(
    string Name,
    IReadOnlyList<string> Columns,
    string ReferencedSchema,
    string ReferencedTable,
    IReadOnlyList<string> ReferencedColumns);

public sealed record DiscoveredTable(
    string SchemaName,
    string TableName,
    DatabaseObjectType ObjectType,
    IReadOnlyList<DiscoveredColumn> Columns,
    IReadOnlyList<string> PrimaryKey,
    IReadOnlyList<DiscoveredForeignKey> ForeignKeys);

public sealed record DiscoveredObject(string SchemaName, string Name, DatabaseObjectType ObjectType);
