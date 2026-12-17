using System.Globalization;
using Volo.Abp;

namespace Supportal.Metadata;

/// <summary>
/// Converts between invariant strings (used in APIs, correction details and audit) and typed CLR values
/// (used as database parameters). Never concatenated into SQL.
/// </summary>
public static class ColumnValueConverter
{
    private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

    public static object? FromInvariantString(ColumnDataKind kind, string? value, string columnName)
    {
        if (value == null)
        {
            return null;
        }

        try
        {
            return kind switch
            {
                ColumnDataKind.String => value,
                ColumnDataKind.Int16 => short.Parse(value, NumberStyles.Integer, Ci),
                ColumnDataKind.Int32 => int.Parse(value, NumberStyles.Integer, Ci),
                ColumnDataKind.Int64 => long.Parse(value, NumberStyles.Integer, Ci),
                ColumnDataKind.Decimal => decimal.Parse(value, NumberStyles.Number, Ci),
                ColumnDataKind.Double => double.Parse(value, NumberStyles.Float, Ci),
                ColumnDataKind.Boolean => ParseBool(value),
                ColumnDataKind.DateTime => DateTime.Parse(value, Ci, DateTimeStyles.RoundtripKind),
                ColumnDataKind.DateTimeOffset => DateTimeOffset.Parse(value, Ci, DateTimeStyles.RoundtripKind),
                ColumnDataKind.Date => DateTime.Parse(value, Ci, DateTimeStyles.RoundtripKind).Date,
                ColumnDataKind.Time => TimeSpan.Parse(value, Ci),
                ColumnDataKind.Guid => Guid.Parse(value),
                ColumnDataKind.Binary => Convert.FromBase64String(value),
                _ => throw new FormatException()
            };
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            throw new BusinessException(SupportalErrorCodes.ValueValidationFailed).WithData("column", columnName);
        }
    }

    public static string? ToInvariantString(object? value)
    {
        return value switch
        {
            null => null,
            DBNull => null,
            string s => s,
            DateTime dt => dt.ToString("o", Ci),
            DateTimeOffset dto => dto.ToString("o", Ci),
            DateOnly d => d.ToString("yyyy-MM-dd", Ci),
            TimeOnly t => t.ToString("HH:mm:ss.FFFFFFF", Ci),
            TimeSpan ts => ts.ToString("c", Ci),
            bool b => b ? "true" : "false",
            byte[] bytes => Convert.ToBase64String(bytes),
            Guid g => g.ToString("D"),
            IFormattable f => f.ToString(null, Ci),
            _ => value.ToString()
        };
    }

    /// <summary>Kinds whose values can safely be compared with "=" for optimistic concurrency.</summary>
    public static bool IsComparable(ColumnDataKind kind) => kind is not (ColumnDataKind.Double or ColumnDataKind.Binary or ColumnDataKind.Other);

    private static bool ParseBool(string value) => value.Trim().ToLowerInvariant() switch
    {
        "true" or "1" or "yes" => true,
        "false" or "0" or "no" => false,
        _ => throw new FormatException()
    };
}
