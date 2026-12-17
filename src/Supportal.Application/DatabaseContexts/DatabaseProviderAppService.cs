using Microsoft.AspNetCore.Authorization;
using Supportal.Permissions;
using Supportal.TargetDatabases;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace Supportal.DatabaseContexts;

[Authorize(SupportalPermissions.Configuration.Providers)]
public class DatabaseProviderAppService : SupportalAppService, IDatabaseProviderAppService
{
    private readonly IRepository<DatabaseProviderConfiguration, Guid> _repository;
    private readonly IDatabaseProviderRegistry _registry;

    public DatabaseProviderAppService(IRepository<DatabaseProviderConfiguration, Guid> repository, IDatabaseProviderRegistry registry)
    {
        _repository = repository;
        _registry = registry;
    }

    public virtual async Task<ListResultDto<DatabaseProviderConfigurationDto>> GetListAsync()
    {
        var configurations = await _repository.GetListAsync();
        var result = Enum.GetValues<DatabaseProviderType>().Select(type =>
        {
            var configuration = configurations.FirstOrDefault(c => c.ProviderType == type);
            var adapter = _registry.Find(type);
            return new DatabaseProviderConfigurationDto
            {
                Id = configuration?.Id ?? Guid.Empty,
                ProviderType = type,
                IsEnabled = configuration?.IsEnabled ?? false,
                IsSecurityTested = configuration?.IsSecurityTested ?? false,
                Notes = configuration?.Notes,
                IsImplemented = adapter != null,
                IsProductionReady = adapter?.IsProductionReady ?? false
            };
        }).ToList();
        return new ListResultDto<DatabaseProviderConfigurationDto>(result);
    }

    public virtual async Task<DatabaseProviderConfigurationDto> UpdateAsync(DatabaseProviderType providerType, UpdateDatabaseProviderConfigurationDto input)
    {
        var adapter = _registry.Find(providerType);
        if (input.IsEnabled && adapter == null)
        {
            // Only providers with an implemented adapter can be enabled.
            throw new Volo.Abp.BusinessException(SupportalErrorCodes.ProviderNotImplemented).WithData("provider", providerType);
        }

        var configuration = await _repository.FirstOrDefaultAsync(c => c.ProviderType == providerType);
        if (configuration == null)
        {
            configuration = new DatabaseProviderConfiguration(GuidGenerator.Create(), providerType, false, false);
            configuration.Update(input.IsEnabled, input.IsSecurityTested, input.Notes);
            await _repository.InsertAsync(configuration, autoSave: true);
        }
        else
        {
            configuration.Update(input.IsEnabled, input.IsSecurityTested, input.Notes);
            await _repository.UpdateAsync(configuration, autoSave: true);
        }

        return new DatabaseProviderConfigurationDto
        {
            Id = configuration.Id,
            ProviderType = providerType,
            IsEnabled = configuration.IsEnabled,
            IsSecurityTested = configuration.IsSecurityTested,
            Notes = configuration.Notes,
            IsImplemented = adapter != null,
            IsProductionReady = adapter?.IsProductionReady ?? false
        };
    }
}
