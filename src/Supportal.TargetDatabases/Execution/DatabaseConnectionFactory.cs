using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Supportal.TargetDatabases.Execution;

/// <summary>
/// Opens a new connection for exactly one resolved context. There is no shared or cached connection object
/// whose target can be switched: ADO.NET pooling is per connection string, which differs per context and intent.
/// </summary>
public class DatabaseConnectionFactory : IDatabaseConnectionFactory, ITransientDependency
{
    private readonly IDatabaseProviderRegistry _providerRegistry;
    private readonly IDatabaseSecretProvider _secretProvider;

    public ILogger<DatabaseConnectionFactory> Logger { get; set; } = NullLogger<DatabaseConnectionFactory>.Instance;

    public DatabaseConnectionFactory(IDatabaseProviderRegistry providerRegistry, IDatabaseSecretProvider secretProvider)
    {
        _providerRegistry = providerRegistry;
        _secretProvider = secretProvider;
    }

    public virtual async Task<TargetDatabaseConnection> OpenAsync(ResolvedDatabaseContext context, CancellationToken cancellationToken = default)
    {
        var provider = _providerRegistry.Get(context.ProviderType);
        try
        {
            return await OpenCoreAsync(context, provider, cancellationToken);
        }
        catch (Exception ex) when (provider.IsAuthenticationFailure(ex))
        {
            // The secret may have been rotated: drop the cached value and try once with a fresh read.
            Logger.LogWarning("Authentication failed for context {ContextCode} ({Intent}); refreshing secret and retrying once.", context.Code, context.Intent);
            _secretProvider.Invalidate(context.SecretReference);
            try
            {
                return await OpenCoreAsync(context, provider, cancellationToken);
            }
            catch (Exception retryEx)
            {
                throw provider.TranslateException(retryEx);
            }
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            Logger.LogWarning(ex, "Could not open a connection for context {ContextCode} ({Intent}).", context.Code, context.Intent);
            throw provider.TranslateException(ex);
        }
    }

    private async Task<TargetDatabaseConnection> OpenCoreAsync(ResolvedDatabaseContext context, IDatabaseProvider provider, CancellationToken cancellationToken)
    {
        var connectionString = await _secretProvider.GetSecretAsync(context.SecretReference, cancellationToken);
        var connection = provider.CreateConnection(connectionString, context);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return new TargetDatabaseConnection(context, provider, connection);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
