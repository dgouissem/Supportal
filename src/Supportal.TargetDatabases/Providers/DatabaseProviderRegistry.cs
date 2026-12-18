using Supportal.DatabaseContexts;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Supportal.TargetDatabases.Providers;

public class DatabaseProviderRegistry : IDatabaseProviderRegistry, ISingletonDependency
{
    public IReadOnlyList<IDatabaseProvider> Providers { get; }

    public DatabaseProviderRegistry(IEnumerable<IDatabaseProvider> providers)
    {
        Providers = providers.ToList();
    }

    public IDatabaseProvider? Find(DatabaseProviderType providerType) => Providers.FirstOrDefault(p => p.ProviderType == providerType);

    public IDatabaseProvider Get(DatabaseProviderType providerType) =>
        Find(providerType) ?? throw new BusinessException(SupportalErrorCodes.ProviderNotImplemented).WithData("provider", providerType);
}
