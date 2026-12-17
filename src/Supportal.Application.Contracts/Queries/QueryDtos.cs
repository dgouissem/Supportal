using System.ComponentModel.DataAnnotations;
using Supportal.Metadata;
using Volo.Abp.Application.Dtos;

namespace Supportal.Queries;

public class QueryParameterDto
{
    [Required, RegularExpression(QueryConsts.ParameterNameRegex)]
    public string Name { get; set; } = default!;
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public QueryParameterType DataType { get; set; }
    public bool IsRequired { get; set; }
    public string? DefaultValue { get; set; }
    public int? MaxLength { get; set; }
    public decimal? MinValue { get; set; }
    public decimal? MaxValue { get; set; }
    public string? ValidationRegex { get; set; }
    public string? AllowedValues { get; set; }
    public int Order { get; set; }
}

public class QueryVersionDto : EntityDto<Guid>
{
    public int VersionNumber { get; set; }
    public QueryDefinitionType DefinitionType { get; set; }
    public string? SqlText { get; set; }
    public string? StoredProcedureName { get; set; }
    public QueryVersionStatus Status { get; set; }
    public string? ChangeNote { get; set; }
    public string? ExpectedColumns { get; set; }
    public string? CreatedByUserName { get; set; }
    public Guid? CreatorId { get; set; }
    public DateTime CreationTime { get; set; }
    public string? ReviewedByUserName { get; set; }
    public DateTime? ReviewedTime { get; set; }
    public string? ReviewComment { get; set; }
    public List<QueryParameterDto> Parameters { get; set; } = new();
}

public class PredefinedQueryDto : FullAuditedEntityDto<Guid>
{
    public Guid DatabaseContextId { get; set; }
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? BusinessPurpose { get; set; }
    public string? Category { get; set; }
    public QueryKind Kind { get; set; }
    public RiskLevel RiskLevel { get; set; }
    public bool IsActive { get; set; }
    public int TimeoutSeconds { get; set; }
    public int MaxResultRows { get; set; }
    public bool AllowExport { get; set; }
    public string? RequiredPermission { get; set; }
    public int? CurrentVersionNumber { get; set; }
    public List<QueryVersionDto> Versions { get; set; } = new();
}

public class CreatePredefinedQueryDto
{
    [Required, RegularExpression(QueryConsts.CodeRegex)]
    public string Code { get; set; } = default!;

    [Required, StringLength(QueryConsts.MaxNameLength)]
    public string Name { get; set; } = default!;

    public QueryKind Kind { get; set; }

    [StringLength(QueryConsts.MaxDescriptionLength)]
    public string? Description { get; set; }

    [StringLength(QueryConsts.MaxDescriptionLength)]
    public string? BusinessPurpose { get; set; }

    [StringLength(QueryConsts.MaxCategoryLength)]
    public string? Category { get; set; }

    public RiskLevel RiskLevel { get; set; }

    [Range(1, 600)]
    public int TimeoutSeconds { get; set; } = 30;

    [Range(1, 50_000)]
    public int MaxResultRows { get; set; } = 1000;

    public bool AllowExport { get; set; }
    public string? RequiredPermission { get; set; }

    /// <summary>The first version, created as a draft.</summary>
    [Required]
    public CreateQueryVersionDto InitialVersion { get; set; } = new();
}

public class UpdatePredefinedQueryDto
{
    [Required, StringLength(QueryConsts.MaxNameLength)]
    public string Name { get; set; } = default!;

    [StringLength(QueryConsts.MaxDescriptionLength)]
    public string? Description { get; set; }

    [StringLength(QueryConsts.MaxDescriptionLength)]
    public string? BusinessPurpose { get; set; }

    [StringLength(QueryConsts.MaxCategoryLength)]
    public string? Category { get; set; }

    public RiskLevel RiskLevel { get; set; }

    [Range(1, 600)]
    public int TimeoutSeconds { get; set; } = 30;

    [Range(1, 50_000)]
    public int MaxResultRows { get; set; } = 1000;

    public bool AllowExport { get; set; }
    public string? RequiredPermission { get; set; }
}

public class CreateQueryVersionDto
{
    public QueryDefinitionType DefinitionType { get; set; }

    [StringLength(QueryConsts.MaxSqlLength)]
    public string? SqlText { get; set; }

    [StringLength(QueryConsts.MaxStoredProcedureLength)]
    public string? StoredProcedureName { get; set; }

    [StringLength(QueryConsts.MaxChangeNoteLength)]
    public string? ChangeNote { get; set; }

    [StringLength(2048)]
    public string? ExpectedColumns { get; set; }

    public List<QueryParameterDto> Parameters { get; set; } = new();
}

public class ReviewQueryVersionDto
{
    [StringLength(QueryConsts.MaxChangeNoteLength)]
    public string? Comment { get; set; }
}

public class GetQueriesInput
{
    public string? Filter { get; set; }
    public string? Category { get; set; }
}

/// <summary>What a support engineer sees in the catalog: the approved definition's parameters, never other versions.</summary>
public class CatalogQueryDto : EntityDto<Guid>
{
    public string Code { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? BusinessPurpose { get; set; }
    public string? Category { get; set; }
    public QueryKind Kind { get; set; }
    public RiskLevel RiskLevel { get; set; }
    public int VersionNumber { get; set; }
    public bool CanExport { get; set; }
    public string? ExpectedColumns { get; set; }
    public List<QueryParameterDto> Parameters { get; set; } = new();
}

public class ExecuteQueryInput
{
    public Dictionary<string, string?> Parameters { get; set; } = new();

    [Range(0, int.MaxValue)]
    public int SkipCount { get; set; }

    [Range(1, 1000)]
    public int MaxResultCount { get; set; } = 50;
}

public class QueryResultDto
{
    public Guid ExecutionId { get; set; }
    public int VersionNumber { get; set; }
    public List<string> Columns { get; set; } = new();
    public List<List<string?>> Rows { get; set; } = new();
    public long TotalCount { get; set; }
    public bool Truncated { get; set; }
    public long ElapsedMilliseconds { get; set; }
}

public class QueryExecutionLogDto : EntityDto<Guid>
{
    public Guid DatabaseContextId { get; set; }
    public string DatabaseContextName { get; set; } = default!;
    public Guid PredefinedQueryId { get; set; }
    public string QueryCode { get; set; } = default!;
    public int? QueryVersionNumber { get; set; }
    public string? UserName { get; set; }
    public string? ParametersJson { get; set; }
    public int RowCount { get; set; }
    public bool Truncated { get; set; }
    public long DurationMilliseconds { get; set; }
    public QueryExecutionStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public bool IsExport { get; set; }
    public string? CorrelationId { get; set; }
    public DateTime CreationTime { get; set; }
}

public class GetQueryExecutionsInput : PagedResultRequestDto
{
    public Guid? QueryId { get; set; }
    public bool OnlyMine { get; set; } = true;
}

public class PendingQueryVersionDto
{
    public Guid QueryId { get; set; }
    public Guid DatabaseContextId { get; set; }
    public string DatabaseContextName { get; set; } = default!;
    public string QueryCode { get; set; } = default!;
    public string QueryName { get; set; } = default!;
    public QueryKind Kind { get; set; }
    public QueryVersionDto Version { get; set; } = default!;
}
