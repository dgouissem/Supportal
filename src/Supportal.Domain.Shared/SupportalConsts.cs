namespace Supportal;

public static class SupportalConsts
{
    public const string DbTablePrefix = "Sup";
    public const string DbSchema = null!;
    public const string ConnectionStringName = "Default";

    /// <summary>Cookie that remembers the user's selected database context (UI convenience only, never used for authorization).</summary>
    public const string SelectedContextCookieName = "Supportal.SelectedContext";
}
