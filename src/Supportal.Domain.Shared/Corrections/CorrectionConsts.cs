namespace Supportal.Corrections;

public static class CorrectionConsts
{
    public const int MaxIncidentReferenceLength = 64;
    public const int MaxJustificationLength = 4000;
    public const int MaxCommentLength = 2000;
    public const int MaxValueLength = 16 * 1024;
    public const int MaxRecordKeyLength = 2048;
    public const int MaxErrorLength = 4000;
    public const int PayloadHashLength = 64;

    /// <summary>Default format for incident/ticket references (configurable through settings).</summary>
    public const string DefaultIncidentReferenceRegex = "^[A-Za-z]{2,10}-?[0-9]{1,12}$";
}
