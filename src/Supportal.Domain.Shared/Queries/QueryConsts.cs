namespace Supportal.Queries;

public static class QueryConsts
{
    public const int MaxCodeLength = 64;
    public const int MaxNameLength = 256;
    public const int MaxDescriptionLength = 2048;
    public const int MaxCategoryLength = 128;
    public const int MaxSqlLength = 64 * 1024;
    public const int MaxStoredProcedureLength = 256;
    public const int MaxPermissionNameLength = 256;
    public const int MaxChangeNoteLength = 1024;
    public const int MaxParameterNameLength = 64;
    public const int MaxParameterValueLength = 4000;
    public const int MaxAllowedValuesLength = 4000;

    public const string ParameterNameRegex = "^[A-Za-z_][A-Za-z0-9_]{0,63}$";
    public const string CodeRegex = "^[A-Za-z0-9][A-Za-z0-9_.-]{1,63}$";
}
