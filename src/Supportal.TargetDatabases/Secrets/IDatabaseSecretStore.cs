namespace Supportal.TargetDatabases.Secrets;

/// <summary>One backing store for secrets, selected by reference prefix.</summary>
public interface IDatabaseSecretStore
{
    string Prefix { get; }
    bool IsEnabled { get; }
    Task<string?> GetAsync(string name, CancellationToken cancellationToken);
}
