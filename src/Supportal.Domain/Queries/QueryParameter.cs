using System.Text.RegularExpressions;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace Supportal.Queries;

/// <summary>A typed, validated input of a query version. Values are always bound as database parameters.</summary>
public class QueryParameter : Entity<Guid>
{
    public Guid QueryVersionId { get; private set; }
    public string Name { get; private set; } = default!;
    public string? DisplayName { get; private set; }
    public string? Description { get; private set; }
    public QueryParameterType DataType { get; private set; }
    public bool IsRequired { get; private set; }
    public string? DefaultValue { get; private set; }
    public int? MaxLength { get; private set; }
    public decimal? MinValue { get; private set; }
    public decimal? MaxValue { get; private set; }
    public string? ValidationRegex { get; private set; }

    /// <summary>Optional pipe-separated list of allowed values.</summary>
    public string? AllowedValues { get; private set; }
    public int Order { get; private set; }

    protected QueryParameter()
    {
    }

    public QueryParameter(
        Guid id,
        Guid queryVersionId,
        string name,
        QueryParameterType dataType,
        bool isRequired,
        int order,
        string? displayName = null,
        string? description = null,
        string? defaultValue = null,
        int? maxLength = null,
        decimal? minValue = null,
        decimal? maxValue = null,
        string? validationRegex = null,
        string? allowedValues = null) : base(id)
    {
        Check.NotNullOrWhiteSpace(name, nameof(name), QueryConsts.MaxParameterNameLength);
        if (!Regex.IsMatch(name, QueryConsts.ParameterNameRegex))
        {
            throw new BusinessException(SupportalErrorCodes.QueryParameterInvalid).WithData("name", name);
        }

        if (!string.IsNullOrWhiteSpace(validationRegex))
        {
            try
            {
                _ = new Regex(validationRegex, RegexOptions.None, TimeSpan.FromMilliseconds(100));
            }
            catch (ArgumentException)
            {
                throw new BusinessException(SupportalErrorCodes.QueryParameterInvalid).WithData("name", name);
            }
        }

        if (minValue.HasValue && maxValue.HasValue && minValue > maxValue)
        {
            throw new BusinessException(SupportalErrorCodes.QueryParameterInvalid).WithData("name", name);
        }

        QueryVersionId = queryVersionId;
        Name = name;
        DataType = dataType;
        IsRequired = isRequired;
        Order = order;
        DisplayName = displayName;
        Description = description;
        DefaultValue = defaultValue;
        MaxLength = maxLength;
        MinValue = minValue;
        MaxValue = maxValue;
        ValidationRegex = string.IsNullOrWhiteSpace(validationRegex) ? null : validationRegex;
        AllowedValues = string.IsNullOrWhiteSpace(allowedValues) ? null : Check.Length(allowedValues, nameof(allowedValues), QueryConsts.MaxAllowedValuesLength);
    }

    public IReadOnlyList<string> GetAllowedValues() =>
        AllowedValues?.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? Array.Empty<string>();
}
