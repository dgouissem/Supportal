using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Supportal.TargetDatabases.Secrets;

/// <summary>
/// Azure Key Vault store (<c>kv:secret-name</c>). Uses the host's managed identity / DefaultAzureCredential, so no
/// vault credential is stored in Supportal. Rotating a secret in the vault requires no Supportal change.
/// </summary>
[ExposeServices(typeof(IDatabaseSecretStore))]
public class AzureKeyVaultSecretStore : IDatabaseSecretStore, ISingletonDependency
{
    private readonly SupportalTargetDatabaseOptions _options;
    private SecretClient? _client;

    public AzureKeyVaultSecretStore(IOptions<SupportalTargetDatabaseOptions> options)
    {
        _options = options.Value;
    }

    public string Prefix => "kv";
    public bool IsEnabled => !string.IsNullOrWhiteSpace(_options.KeyVaultUri);

    public async Task<string?> GetAsync(string name, CancellationToken cancellationToken)
    {
        _client ??= new SecretClient(new Uri(_options.KeyVaultUri!), new DefaultAzureCredential());
        try
        {
            var response = await _client.GetSecretAsync(name, cancellationToken: cancellationToken);
            return response.Value.Value;
        }
        catch (Azure.RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }
}

/// <summary>Environment variable store (<c>env:NAME</c>), for platforms that inject secrets as environment variables.</summary>
[ExposeServices(typeof(IDatabaseSecretStore))]
public class EnvironmentSecretStore : IDatabaseSecretStore, ISingletonDependency
{
    private readonly SupportalTargetDatabaseOptions _options;

    public EnvironmentSecretStore(IOptions<SupportalTargetDatabaseOptions> options)
    {
        _options = options.Value;
    }

    public string Prefix => "env";
    public bool IsEnabled => _options.AllowEnvironmentSecrets;

    public Task<string?> GetAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(Environment.GetEnvironmentVariable(name));
}

/// <summary>
/// Host configuration store (<c>config:name</c> → <c>TargetDatabaseSecrets:name</c>), e.g. user-secrets in development.
/// Disabled unless <see cref="SupportalTargetDatabaseOptions.AllowConfigurationSecrets"/> is set.
/// </summary>
[ExposeServices(typeof(IDatabaseSecretStore))]
public class ConfigurationSecretStore : IDatabaseSecretStore, ISingletonDependency
{
    private readonly IConfiguration _configuration;
    private readonly SupportalTargetDatabaseOptions _options;

    public ConfigurationSecretStore(IConfiguration configuration, IOptions<SupportalTargetDatabaseOptions> options)
    {
        _configuration = configuration;
        _options = options.Value;
    }

    public string Prefix => "config";
    public bool IsEnabled => _options.AllowConfigurationSecrets;

    public Task<string?> GetAsync(string name, CancellationToken cancellationToken) =>
        Task.FromResult(_configuration[$"TargetDatabaseSecrets:{name}"]);
}
