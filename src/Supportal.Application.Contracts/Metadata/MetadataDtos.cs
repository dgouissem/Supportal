using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace Supportal.Metadata;

public class DiscoveredObjectDto
{
    public string SchemaName { get; set; } = default!;
    public string Name { get; set; } = default!;
    public DatabaseObjectType ObjectType { get; set; }
    /// <summary>Set when the object is already configured in Supportal.</summary>
    public Guid? AuthorizedTableId { get; set; }
}

public class AuthorizedSchemaDto : FullAuditedEntityDto<Guid>
{
    public Guid DatabaseContextId { get; set; }
    public string SchemaName { get; set; } = default!;
    public string? Description { get; set; }
    public bool IsEnabled { get; set; }
}

public class CreateAuthorizedSchemaDto
{
    [Required, RegularExpression(MetadataConsts.IdentifierRegex)]
    public string SchemaName { get; set; } = default!;

    [StringLength(MetadataConsts.MaxDescriptionLength)]
    public string? Description { get; set; }
}

public class UpdateAuthorizedSchemaDto
{
    [StringLength(MetadataConsts.MaxDescriptionLength)]
    public string? Description { get; set; }

    public bool IsEnabled { get; set; }
}

public class AuthorizedColumnDto : EntityDto<Guid>
{
    public string ColumnName { get; set; } = default!;
    public string? DisplayName { get; set; }
    public string DataType { get; set; } = default!;
    public ColumnDataKind DataKind { get; set; }
    public int? MaxLength { get; set; }
    public bool IsNullable { get; set; }
    public bool IsPrimaryKey { get; set; }
    public int PrimaryKeyOrder { get; set; }
    public bool IsIdentity { get; set; }
    public bool IsComputed { get; set; }
    public int Ordinal { get; set; }
    public bool IsVisible { get; set; }
    public bool IsDisplayColumn { get; set; }
    public bool IsEditable { get; set; }
    public bool IsProtected { get; set; }
    public bool IsSensitive { get; set; }
    public bool IsSearchable { get; set; }
    public bool IsFilterable { get; set; }
    public bool IsSortable { get; set; }
    public bool IsRequired { get; set; }
    public bool IsConcurrencyToken { get; set; }
    public string? ValidationRegex { get; set; }
}

public class TableOperationPermissionDto
{
    public string ProviderName { get; set; } = default!;
    public string ProviderKey { get; set; } = default!;
    public TableOperations AllowedOperations { get; set; }
}

public class AuthorizedTableDto : FullAuditedEntityDto<Guid>
{
    public Guid DatabaseContextId { get; set; }
    public Guid AuthorizedSchemaId { get; set; }
    public string SchemaName { get; set; } = default!;
    public string TableName { get; set; } = default!;
    public DatabaseObjectType ObjectType { get; set; }
    public string DisplayName { get; set; } = default!;
    public string? Description { get; set; }
    public bool IsEnabled { get; set; }
    public TableOperations AllowedOperations { get; set; }
    public RiskLevel RiskLevel { get; set; }
    public int MaxResultCount { get; set; }
    public int MaxAffectedRecords { get; set; }
    public bool AlwaysRequireApproval { get; set; }
    public string? DefaultSortColumn { get; set; }
    public List<AuthorizedColumnDto> Columns { get; set; } = new();
    public List<TableOperationPermissionDto> OperationPermissions { get; set; } = new();
    public string ConcurrencyStamp { get; set; } = default!;
}

public class ImportTableInput
{
    [Required, RegularExpression(MetadataConsts.IdentifierRegex)]
    public string SchemaName { get; set; } = default!;

    [Required, RegularExpression(MetadataConsts.IdentifierRegex)]
    public string TableName { get; set; } = default!;
}

public class UpdateAuthorizedTableDto
{
    [Required, StringLength(MetadataConsts.MaxDisplayNameLength)]
    public string DisplayName { get; set; } = default!;

    [StringLength(MetadataConsts.MaxDescriptionLength)]
    public string? Description { get; set; }

    public bool IsEnabled { get; set; }
    public TableOperations AllowedOperations { get; set; }
    public RiskLevel RiskLevel { get; set; }

    [Range(1, MetadataConsts.MaxDefaultMaxResultCount)]
    public int MaxResultCount { get; set; } = 500;

    [Range(1, 10_000)]
    public int MaxAffectedRecords { get; set; } = 1;

    public bool AlwaysRequireApproval { get; set; }
    public string? DefaultSortColumn { get; set; }

    /// <summary>Optional override of the primary key (e.g. for views or tables without a declared key).</summary>
    public List<string>? PrimaryKeyColumns { get; set; }

    public string? ConcurrencyStamp { get; set; }
}

public class UpdateAuthorizedColumnDto
{
    [Required]
    public string ColumnName { get; set; } = default!;

    [StringLength(MetadataConsts.MaxDisplayNameLength)]
    public string? DisplayName { get; set; }

    public bool IsVisible { get; set; }
    public bool IsDisplayColumn { get; set; }
    public bool IsEditable { get; set; }
    public bool IsProtected { get; set; }
    public bool IsSensitive { get; set; }
    public bool IsSearchable { get; set; }
    public bool IsFilterable { get; set; }
    public bool IsSortable { get; set; }
    public bool IsRequired { get; set; }
    public bool IsConcurrencyToken { get; set; }

    [StringLength(MetadataConsts.MaxValidationRegexLength)]
    public string? ValidationRegex { get; set; }
}

public class SetTableOperationPermissionDto
{
    [Required, RegularExpression("^(U|R)$")]
    public string ProviderName { get; set; } = default!;

    [Required, StringLength(256)]
    public string ProviderKey { get; set; } = default!;

    /// <summary>None removes the row.</summary>
    public TableOperations AllowedOperations { get; set; }
}
