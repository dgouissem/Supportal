using System.ComponentModel.DataAnnotations;
using Supportal.Metadata;

namespace Supportal.DataExplorer;

public class ExplorerSchemaDto
{
    public string SchemaName { get; set; } = default!;
    public List<ExplorerTableDto> Tables { get; set; } = new();
}

public class ExplorerTableDto
{
    public Guid Id { get; set; }
    public string SchemaName { get; set; } = default!;
    public string TableName { get; set; } = default!;
    public string DisplayName { get; set; } = default!;
    public string? Description { get; set; }
    public DatabaseObjectType ObjectType { get; set; }
    public RiskLevel RiskLevel { get; set; }
    public bool CanCreate { get; set; }
    public bool CanUpdate { get; set; }
    public bool CanDelete { get; set; }
}

/// <summary>Column metadata the UI uses to build dynamic grids and forms. Only authorized columns are included.</summary>
public class ExplorerColumnDto
{
    public string Name { get; set; } = default!;
    public string DisplayName { get; set; } = default!;
    public ColumnDataKind DataKind { get; set; }
    public string DataType { get; set; } = default!;
    public int? MaxLength { get; set; }
    public bool IsPrimaryKey { get; set; }
    public bool IsNullable { get; set; }
    public bool IsRequired { get; set; }
    public bool IsDisplayColumn { get; set; }
    public bool IsSensitive { get; set; }
    public bool IsMasked { get; set; }
    public bool IsSearchable { get; set; }
    public bool IsFilterable { get; set; }
    public bool IsSortable { get; set; }
    public bool CanUpdate { get; set; }
    public bool CanSetOnCreate { get; set; }
    public string? ValidationRegex { get; set; }
}

public class ExplorerTableMetadataDto : ExplorerTableDto
{
    public List<ExplorerColumnDto> Columns { get; set; } = new();
    public int MaxResultCount { get; set; }
    public int DefaultPageSize { get; set; }
}

public class RecordFilterDto
{
    [Required]
    public string Column { get; set; } = default!;
    public FilterOperator Operator { get; set; }
    public string? Value { get; set; }
}

public class GetRecordsInput
{
    public string? Search { get; set; }
    public List<RecordFilterDto> Filters { get; set; } = new();
    public string? SortColumn { get; set; }
    public bool SortDescending { get; set; }

    [Range(0, int.MaxValue)]
    public int SkipCount { get; set; }

    [Range(1, 500)]
    public int MaxResultCount { get; set; } = 25;
}

/// <summary>Values are invariant strings; sensitive values are masked unless the user may see them.</summary>
public class RecordPageDto
{
    public List<string> Columns { get; set; } = new();
    public List<Dictionary<string, string?>> Rows { get; set; } = new();
    public long TotalCount { get; set; }
    public long ElapsedMilliseconds { get; set; }
}

public class RecordDto
{
    public Dictionary<string, string?> Key { get; set; } = new();
    public Dictionary<string, string?> Values { get; set; } = new();
}

public class GetRecordInput
{
    /// <summary>Primary key column → value.</summary>
    [Required]
    public Dictionary<string, string?> Key { get; set; } = new();
}
