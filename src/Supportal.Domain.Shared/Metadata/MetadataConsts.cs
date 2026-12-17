namespace Supportal.Metadata;

public static class MetadataConsts
{
    public const int MaxIdentifierLength = 128;
    public const int MaxDisplayNameLength = 256;
    public const int MaxDescriptionLength = 1024;
    public const int MaxDataTypeLength = 128;
    public const int MaxValidationRegexLength = 512;
    public const int MaxDefaultMaxResultCount = 50_000;

    /// <summary>
    /// Allowed characters for schema/table/column identifiers. Identifiers are additionally quoted by the
    /// provider dialect, but we refuse anything unusual so allowlisted metadata cannot smuggle SQL.
    /// </summary>
    public const string IdentifierRegex = "^[A-Za-z_][A-Za-z0-9_$#@ -]{0,127}$";
}
