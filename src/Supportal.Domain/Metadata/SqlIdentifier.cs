using System.Text.RegularExpressions;
using Volo.Abp;

namespace Supportal.Metadata;

public static class SqlIdentifier
{
    private static readonly Regex Pattern = new(MetadataConsts.IdentifierRegex, RegexOptions.Compiled);

    public static bool IsValid(string? identifier) => identifier != null && Pattern.IsMatch(identifier);

    public static string Ensure(string? identifier, string parameterName)
    {
        if (!IsValid(identifier))
        {
            throw new BusinessException(SupportalErrorCodes.InvalidIdentifier).WithData("name", identifier ?? "(null)");
        }

        return identifier!;
    }
}
