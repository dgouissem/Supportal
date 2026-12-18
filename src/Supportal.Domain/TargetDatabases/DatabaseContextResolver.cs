using Supportal.DatabaseContexts;
using Supportal.Safety;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace Supportal.TargetDatabases;

public class DatabaseContextResolver : IDatabaseContextResolver, ITransientDependency
{
    private readonly IRepository<DatabaseContext, Guid> _contextRepository;
    private readonly IRepository<DatabaseProviderConfiguration, Guid> _providerConfigurationRepository;
    private readonly IDatabaseProviderRegistry _providerRegistry;
    private readonly WriteSafetyChecker _writeSafetyChecker;

    public DatabaseContextResolver(
        IRepository<DatabaseContext, Guid> contextRepository,
        IRepository<DatabaseProviderConfiguration, Guid> providerConfigurationRepository,
        IDatabaseProviderRegistry providerRegistry,
        WriteSafetyChecker writeSafetyChecker)
    {
        _contextRepository = contextRepository;
        _providerConfigurationRepository = providerConfigurationRepository;
        _providerRegistry = providerRegistry;
        _writeSafetyChecker = writeSafetyChecker;
    }

    public virtual async Task<ResolvedDatabaseContext> ResolveAsync(Guid contextId, DatabaseAccessIntent intent, CancellationToken cancellationToken = default)
    {
        var context = await _contextRepository.FindAsync(contextId, includeDetails: true, cancellationToken)
                      ?? throw new BusinessException(SupportalErrorCodes.ContextNotFound);

        if (!context.IsUsable)
        {
            throw new BusinessException(SupportalErrorCodes.ContextNotActive).WithData("code", context.Code);
        }

        await EnsureProviderUsableAsync(context);

        string? secret;
        if (intent == DatabaseAccessIntent.Write)
        {
            await _writeSafetyChecker.EnsureWritesAllowedAsync(context);
            secret = context.GetSecretReference(SecretPurpose.Write);
        }
        else
        {
            secret = context.GetSecretReference(SecretPurpose.Read);
        }

        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new BusinessException(SupportalErrorCodes.SecretReferenceMissing).WithData("purpose", intent);
        }

        return new ResolvedDatabaseContext(
            context.Id,
            context.Code,
            context.Name,
            context.ApplicationName,
            context.Environment,
            context.ProviderType,
            context.ConfigurationVersion,
            intent,
            secret,
            context.ConnectionTimeoutSeconds,
            context.CommandTimeoutSeconds,
            context.MaxQueryExecutionSeconds,
            context.MaxResultRows,
            context.DefaultPageSize,
            context.MaxAffectedRecords);
    }

    /// <summary>Resolves for a connectivity test: allowed for inactive (but not archived) contexts, always read intent.</summary>
    public virtual async Task<ResolvedDatabaseContext> ResolveForConnectionTestAsync(Guid contextId, CancellationToken cancellationToken = default)
    {
        var context = await _contextRepository.FindAsync(contextId, includeDetails: true, cancellationToken)
                      ?? throw new BusinessException(SupportalErrorCodes.ContextNotFound);
        if (context.Status == DatabaseContextStatus.Archived)
        {
            throw new BusinessException(SupportalErrorCodes.ContextArchived).WithData("code", context.Code);
        }

        await EnsureProviderUsableAsync(context);
        var secret = context.GetSecretReference(SecretPurpose.Read)
                     ?? throw new BusinessException(SupportalErrorCodes.SecretReferenceMissing).WithData("purpose", SecretPurpose.Read);

        return new ResolvedDatabaseContext(
            context.Id, context.Code, context.Name, context.ApplicationName, context.Environment, context.ProviderType,
            context.ConfigurationVersion, DatabaseAccessIntent.Read, secret,
            context.ConnectionTimeoutSeconds, context.CommandTimeoutSeconds, context.MaxQueryExecutionSeconds,
            context.MaxResultRows, context.DefaultPageSize, context.MaxAffectedRecords);
    }

    protected virtual async Task EnsureProviderUsableAsync(DatabaseContext context)
    {
        var adapter = _providerRegistry.Find(context.ProviderType)
                      ?? throw new BusinessException(SupportalErrorCodes.ProviderNotImplemented).WithData("provider", context.ProviderType);

        var configuration = await _providerConfigurationRepository.FirstOrDefaultAsync(x => x.ProviderType == context.ProviderType);
        if (configuration == null || !configuration.IsEnabled)
        {
            throw new BusinessException(SupportalErrorCodes.ProviderNotEnabled).WithData("provider", context.ProviderType);
        }

        if (context.IsProduction && (!adapter.IsProductionReady || !configuration.IsSecurityTested))
        {
            throw new BusinessException(SupportalErrorCodes.ProviderNotAllowedInProduction).WithData("provider", context.ProviderType);
        }
    }
}
