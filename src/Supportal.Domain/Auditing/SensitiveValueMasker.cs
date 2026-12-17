namespace Supportal.Auditing;

public static class SensitiveValueMasker
{
    public const string Mask = "••••••";

    public static string? MaskIf(bool isSensitive, string? value) => isSensitive && value != null ? Mask : value;
}
