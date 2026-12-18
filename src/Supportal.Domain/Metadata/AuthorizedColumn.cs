using System.Text.RegularExpressions;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace Supportal.Metadata;

/// <summary>
/// Column-level configuration. Columns are hidden and read-only until an administrator says otherwise.
/// </summary>
public class AuthorizedColumn : Entity<Guid>
{
    public Guid AuthorizedTableId { get; private set; }
    public string ColumnName { get; private set; } = default!;
    public string? DisplayName { get; private set; }
    public string DataType { get; private set; } = default!;
    public ColumnDataKind DataKind { get; private set; }
    public int? MaxLength { get; private set; }
    public bool IsNullable { get; private set; }
    public bool IsPrimaryKey { get; private set; }
    public int PrimaryKeyOrder { get; private set; }
    public bool IsIdentity { get; private set; }
    public bool IsComputed { get; private set; }
    public int Ordinal { get; private set; }

    /// <summary>Shown in grids and details.</summary>
    public bool IsVisible { get; private set; }

    /// <summary>Shown in the grid (subset of visible columns).</summary>
    public bool IsDisplayColumn { get; private set; }
    public bool IsEditable { get; private set; }

    /// <summary>Never editable, even if marked editable (for example audit columns owned by the target app).</summary>
    public bool IsProtected { get; private set; }
    public bool IsSensitive { get; private set; }
    public bool IsSearchable { get; private set; }
    public bool IsFilterable { get; private set; }
    public bool IsSortable { get; private set; }
    public bool IsRequired { get; private set; }
    public string? ValidationRegex { get; private set; }

    /// <summary>Used for optimistic concurrency checks (for example a rowversion column).</summary>
    public bool IsConcurrencyToken { get; private set; }

    protected AuthorizedColumn()
    {
    }

    internal AuthorizedColumn(
        Guid id,
        Guid authorizedTableId,
        string columnName,
        string dataType,
        ColumnDataKind dataKind,
        bool isNullable,
        int ordinal) : base(id)
    {
        AuthorizedTableId = authorizedTableId;
        ColumnName = SqlIdentifier.Ensure(columnName, nameof(columnName));
        DataType = Check.NotNullOrWhiteSpace(dataType, nameof(dataType), MetadataConsts.MaxDataTypeLength);
        DataKind = dataKind;
        IsNullable = isNullable;
        Ordinal = ordinal;
    }

    /// <summary>Can be changed by an update. Primary key values identify the record and are never updated through Supportal.</summary>
    public bool CanUpdate => IsVisible && IsEditable && !IsProtected && !IsIdentity && !IsComputed && !IsPrimaryKey;

    /// <summary>Can be supplied when creating a record (non-identity key columns included).</summary>
    public bool CanSetOnCreate => IsVisible && !IsProtected && !IsIdentity && !IsComputed && (IsEditable || IsPrimaryKey);

    public void SetStructure(string dataType, ColumnDataKind dataKind, int? maxLength, bool isNullable, bool isIdentity, bool isComputed, int ordinal)
    {
        DataType = Check.NotNullOrWhiteSpace(dataType, nameof(dataType), MetadataConsts.MaxDataTypeLength);
        DataKind = dataKind;
        MaxLength = maxLength;
        IsNullable = isNullable;
        IsIdentity = isIdentity;
        IsComputed = isComputed;
        Ordinal = ordinal;
    }

    public void SetPrimaryKey(bool isPrimaryKey, int order)
    {
        IsPrimaryKey = isPrimaryKey;
        PrimaryKeyOrder = isPrimaryKey ? order : 0;
    }

    public void Configure(
        string? displayName,
        bool isVisible,
        bool isDisplayColumn,
        bool isEditable,
        bool isProtected,
        bool isSensitive,
        bool isSearchable,
        bool isFilterable,
        bool isSortable,
        bool isRequired,
        bool isConcurrencyToken,
        string? validationRegex)
    {
        if (!string.IsNullOrWhiteSpace(validationRegex))
        {
            Check.Length(validationRegex, nameof(validationRegex), MetadataConsts.MaxValidationRegexLength);
            try
            {
                _ = new Regex(validationRegex, RegexOptions.None, TimeSpan.FromMilliseconds(100));
            }
            catch (ArgumentException)
            {
                throw new BusinessException(SupportalErrorCodes.ValueValidationFailed).WithData("column", ColumnName);
            }
        }

        DisplayName = Check.Length(displayName, nameof(displayName), MetadataConsts.MaxDisplayNameLength);
        IsVisible = isVisible;
        IsDisplayColumn = isVisible && isDisplayColumn;
        IsEditable = isEditable;
        IsProtected = isProtected;
        IsSensitive = isSensitive;
        IsSearchable = isVisible && isSearchable && !isSensitive;
        IsFilterable = isVisible && isFilterable;
        IsSortable = isVisible && isSortable;
        IsRequired = isRequired;
        IsConcurrencyToken = isConcurrencyToken;
        ValidationRegex = string.IsNullOrWhiteSpace(validationRegex) ? null : validationRegex;
    }
}
