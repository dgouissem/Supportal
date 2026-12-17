using System.Globalization;
using System.Text.RegularExpressions;
using Volo.Abp;

namespace Supportal.Queries;

/// <summary>Validates raw user input against a version's parameter definitions and converts it to typed values.</summary>
public static class QueryParameterBinder
{
    public static IReadOnlyDictionary<string, object?> Bind(QueryVersion version, IDictionary<string, string?>? input)
    {
        input ??= new Dictionary<string, string?>();
        var known = version.Parameters.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = input.Keys.FirstOrDefault(k => !known.Contains(k));
        if (unknown != null)
        {
            throw new BusinessException(SupportalErrorCodes.QueryParameterUnknown).WithData("name", unknown);
        }

        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameter in version.Parameters.OrderBy(p => p.Order))
        {
            var raw = input.FirstOrDefault(kv => string.Equals(kv.Key, parameter.Name, StringComparison.OrdinalIgnoreCase)).Value;
            if (string.IsNullOrWhiteSpace(raw))
            {
                raw = parameter.DefaultValue;
            }

            if (string.IsNullOrWhiteSpace(raw))
            {
                if (parameter.IsRequired)
                {
                    throw new BusinessException(SupportalErrorCodes.QueryParameterRequired).WithData("name", parameter.Name);
                }

                result[parameter.Name] = null;
                continue;
            }

            result[parameter.Name] = Convert(parameter, raw.Trim());
        }

        return result;
    }

    private static object Convert(QueryParameter parameter, string raw)
    {
        if (raw.Length > QueryConsts.MaxParameterValueLength)
        {
            throw Invalid(parameter);
        }

        var allowed = parameter.GetAllowedValues();
        if (allowed.Count > 0 && !allowed.Contains(raw, StringComparer.Ordinal))
        {
            throw Invalid(parameter);
        }

        if (parameter.ValidationRegex != null &&
            !Regex.IsMatch(raw, parameter.ValidationRegex, RegexOptions.None, TimeSpan.FromMilliseconds(200)))
        {
            throw Invalid(parameter);
        }

        var ci = CultureInfo.InvariantCulture;
        object value;
        switch (parameter.DataType)
        {
            case QueryParameterType.String:
                if (parameter.MaxLength.HasValue && raw.Length > parameter.MaxLength.Value)
                {
                    throw Invalid(parameter);
                }

                return raw;
            case QueryParameterType.Int32:
                value = int.TryParse(raw, NumberStyles.Integer, ci, out var i32) ? i32 : throw Invalid(parameter);
                CheckRange(parameter, i32);
                return value;
            case QueryParameterType.Int64:
                value = long.TryParse(raw, NumberStyles.Integer, ci, out var i64) ? i64 : throw Invalid(parameter);
                CheckRange(parameter, i64);
                return value;
            case QueryParameterType.Decimal:
                value = decimal.TryParse(raw, NumberStyles.Number, ci, out var dec) ? dec : throw Invalid(parameter);
                CheckRange(parameter, dec);
                return value;
            case QueryParameterType.Boolean:
                return bool.TryParse(raw, out var b) ? b : throw Invalid(parameter);
            case QueryParameterType.DateTime:
                return DateTime.TryParse(raw, ci, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var dt) ? dt : throw Invalid(parameter);
            case QueryParameterType.Date:
                return DateTime.TryParseExact(raw, "yyyy-MM-dd", ci, DateTimeStyles.None, out var d) ? d.Date : throw Invalid(parameter);
            case QueryParameterType.Guid:
                return Guid.TryParse(raw, out var g) ? g : throw Invalid(parameter);
            default:
                throw Invalid(parameter);
        }
    }

    private static void CheckRange(QueryParameter parameter, decimal value)
    {
        if ((parameter.MinValue.HasValue && value < parameter.MinValue) || (parameter.MaxValue.HasValue && value > parameter.MaxValue))
        {
            throw Invalid(parameter);
        }
    }

    private static BusinessException Invalid(QueryParameter parameter) =>
        new BusinessException(SupportalErrorCodes.QueryParameterInvalid).WithData("name", parameter.Name);
}
