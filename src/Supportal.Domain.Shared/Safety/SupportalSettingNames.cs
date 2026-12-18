namespace Supportal.Safety;

public static class SupportalSettingNames
{
    private const string Prefix = "Supportal";

    /// <summary>Emergency read-only mode: blocks every write against every context.</summary>
    public const string EmergencyReadOnly = Prefix + ".Safety.EmergencyReadOnly";

    /// <summary>Global write kill switch, independent from the emergency flag so operations can tell them apart.</summary>
    public const string WritesEnabled = Prefix + ".Safety.WritesEnabled";

    public const string IncidentReferenceRegex = Prefix + ".Safety.IncidentReferenceRegex";

    /// <summary>Hard upper bound for rows affected by a single write, applied on top of table/context limits.</summary>
    public const string GlobalMaxAffectedRecords = Prefix + ".Safety.GlobalMaxAffectedRecords";
}
