using Microsoft.AspNetCore.Authorization;
using Supportal.Auditing;
using Supportal.Permissions;
using Supportal.TargetDatabases;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;

namespace Supportal.DatabaseContexts;

[Authorize(SupportalPermissions.DatabaseContexts.Default)]
public class DatabaseContextAppService : SupportalAppService, IDatabaseContextAppService
{
    private readonly IRepository<DatabaseContext, Guid> _repository;
    private readonly IRepository<DatabaseContextConfigurationHistory, Guid> _historyRepository;
    private readonly IRepository<DatabaseContextPermission, Guid> _permissionRepository;
    private readonly DatabaseContextManager _manager;
    private readonly DatabaseContextResolver _resolver;
    private readonly IDatabaseQueryExecutor _queryExecutor;
    private readonly SupportalAuditWriter _auditWriter;
    private readonly IIdentityUserRepository _userRepository;

    public DatabaseContextAppService(
        IRepository<DatabaseContext, Guid> repository,
        IRepository<DatabaseContextConfigurationHistory, Guid> historyRepository,
        IRepository<DatabaseContextPermission, Guid> permissionRepository,
        DatabaseContextManager manager,
        DatabaseContextResolver resolver,
        IDatabaseQueryExecutor queryExecutor,
        SupportalAuditWriter auditWriter,
        IIdentityUserRepository userRepository)
    {
        _repository = repository;
        _historyRepository = historyRepository;
        _permissionRepository = permissionRepository;
        _manager = manager;
        _resolver = resolver;
        _queryExecutor = queryExecutor;
        _auditWriter = auditWriter;
        _userRepository = userRepository;
    }

    public virtual async Task<PagedResultDto<DatabaseContextDto>> GetListAsync(GetDatabaseContextsInput input)
    {
        var query = (await _repository.WithDetailsAsync(x => x.SecretReferences))
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), x =>
                x.Code.Contains(input.Filter!) || x.Name.Contains(input.Filter!) || x.ApplicationName.Contains(input.Filter!))
            .WhereIf(!input.ApplicationName.IsNullOrWhiteSpace(), x => x.ApplicationName == input.ApplicationName)
            .WhereIf(input.Environment.HasValue, x => x.Environment == input.Environment)
            .WhereIf(input.Status.HasValue, x => x.Status == input.Status);

        var total = await AsyncExecuter.CountAsync(query);
        var items = await AsyncExecuter.ToListAsync(query
            .OrderBy(x => x.ApplicationName).ThenBy(x => x.Environment).ThenBy(x => x.Name)
            .Skip(input.SkipCount).Take(input.MaxResultCount));
        return new PagedResultDto<DatabaseContextDto>(total, items.Select(x => x.ToDto()).ToList());
    }

    public virtual async Task<DatabaseContextDto> GetAsync(Guid id) => (await _repository.GetAsync(id)).ToDto();

    [Authorize(SupportalPermissions.DatabaseContexts.Manage)]
    public virtual async Task<DatabaseContextDto> CreateAsync(CreateUpdateDatabaseContextDto input)
    {
        var context = await _manager.CreateAsync(input.Code, input.Name, input.ApplicationName, input.Environment,
            input.ProviderType, input.ServerIdentifier, input.DatabaseName);
        Apply(context, input);
        await _repository.InsertAsync(context, autoSave: true);
        await _manager.WriteHistoryAsync(context, DatabaseContextChangeType.Created);
        return context.ToDto();
    }

    [Authorize(SupportalPermissions.DatabaseContexts.Manage)]
    public virtual async Task<DatabaseContextDto> UpdateAsync(Guid id, CreateUpdateDatabaseContextDto input)
    {
        var context = await _repository.GetAsync(id);
        if (!string.Equals(context.Code, input.Code, StringComparison.Ordinal))
        {
            // The code is part of every audit trail and production confirmation; it is immutable.
            throw new UserFriendlyException(L["Supportal:Context:CodeImmutable"]);
        }

        context.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);
        var secretsBefore = (context.GetSecretReference(SecretPurpose.Read), context.GetSecretReference(SecretPurpose.Write));
        context.SetIdentity(input.Name, input.ApplicationName, input.Environment, input.ServerIdentifier, input.DatabaseName);
        context.SetProvider(input.ProviderType);
        Apply(context, input);
        await _repository.UpdateAsync(context, autoSave: true);

        var secretsChanged = secretsBefore != (context.GetSecretReference(SecretPurpose.Read), context.GetSecretReference(SecretPurpose.Write));
        await _manager.WriteHistoryAsync(context, secretsChanged ? DatabaseContextChangeType.SecretReferenceChanged : DatabaseContextChangeType.Updated);
        return context.ToDto();
    }

    [Authorize(SupportalPermissions.DatabaseContexts.Manage)]
    public virtual async Task DeleteAsync(Guid id)
    {
        var context = await _repository.GetAsync(id);
        await _manager.EnsureCanDeleteAsync(context);
        await _repository.DeleteAsync(context);
    }

    [Authorize(SupportalPermissions.DatabaseContexts.Manage)]
    public virtual Task<DatabaseContextDto> ActivateAsync(Guid id, ChangeContextStateInput input) =>
        ChangeStateAsync(id, c => c.Activate(), DatabaseContextChangeType.Activated, input.Comment);

    [Authorize(SupportalPermissions.DatabaseContexts.Manage)]
    public virtual Task<DatabaseContextDto> DeactivateAsync(Guid id, ChangeContextStateInput input) =>
        ChangeStateAsync(id, c => c.Deactivate(), DatabaseContextChangeType.Deactivated, input.Comment);

    [Authorize(SupportalPermissions.DatabaseContexts.Manage)]
    public virtual Task<DatabaseContextDto> ArchiveAsync(Guid id, ChangeContextStateInput input) =>
        ChangeStateAsync(id, c => c.Archive(), DatabaseContextChangeType.Archived, input.Comment);

    [Authorize(SupportalPermissions.DatabaseContexts.Manage)]
    public virtual Task<DatabaseContextDto> DisableWritesAsync(Guid id, ChangeContextStateInput input) =>
        ChangeStateAsync(id, c => c.DisableWrites(), DatabaseContextChangeType.WritesDisabled, input.Comment);

    [Authorize(SupportalPermissions.DatabaseContexts.Manage)]
    public virtual Task<DatabaseContextDto> EnableWritesAsync(Guid id, ChangeContextStateInput input) =>
        ChangeStateAsync(id, c => c.EnableWrites(), DatabaseContextChangeType.WritesEnabled, input.Comment);

    /// <summary>Opens a read connection and runs SELECT 1. Never writes, never returns credentials.</summary>
    [Authorize(SupportalPermissions.DatabaseContexts.TestConnection)]
    public virtual async Task<ConnectionTestResultDto> TestConnectionAsync(Guid id)
    {
        var resolved = await _resolver.ResolveForConnectionTestAsync(id);
        var result = await _queryExecutor.TestConnectionAsync(resolved);

        var context = await _repository.GetAsync(id);
        var availability = result.Success ? DatabaseAvailabilityStatus.Available : DatabaseAvailabilityStatus.Unavailable;
        context.RecordHealth(availability, result.Message, Clock.Now);
        await _repository.UpdateAsync(context);

        await _auditWriter.WriteAccessAsync(resolved, DataAccessType.ConnectionTested,
            result.Success ? OperationOutcome.Succeeded : OperationOutcome.Failed, details: result.Message);

        return new ConnectionTestResultDto
        {
            Success = result.Success,
            ElapsedMilliseconds = result.ElapsedMilliseconds,
            Message = result.Message,
            ServerVersion = result.ServerVersion,
            Availability = availability
        };
    }

    public virtual async Task<ListResultDto<DatabaseContextHistoryDto>> GetHistoryAsync(Guid id)
    {
        var items = await _historyRepository.GetListAsync(x => x.DatabaseContextId == id);
        return new ListResultDto<DatabaseContextHistoryDto>(items.OrderByDescending(x => x.CreationTime).Select(x => x.ToDto()).ToList());
    }

    [Authorize(SupportalPermissions.DatabaseContexts.ManagePermissions)]
    public virtual async Task<ListResultDto<DatabaseContextPermissionDto>> GetPermissionsAsync(Guid id)
    {
        var grants = await _permissionRepository.GetListAsync(x => x.DatabaseContextId == id);
        var userIds = grants.Where(g => g.ProviderName == PermissionGrantProviderNames.User)
            .Select(g => Guid.TryParse(g.ProviderKey, out var uid) ? uid : Guid.Empty)
            .Where(g => g != Guid.Empty).ToList();
        var users = userIds.Count == 0 ? new List<IdentityUser>() : await _userRepository.GetListByIdsAsync(userIds);

        return new ListResultDto<DatabaseContextPermissionDto>(grants.Select(g =>
        {
            var dto = g.ToDto();
            dto.DisplayName = g.ProviderName == PermissionGrantProviderNames.Role
                ? g.ProviderKey
                : users.FirstOrDefault(u => u.Id.ToString() == g.ProviderKey)?.UserName ?? g.ProviderKey;
            return dto;
        }).ToList());
    }

    [Authorize(SupportalPermissions.DatabaseContexts.ManagePermissions)]
    public virtual async Task<DatabaseContextPermissionDto> SetPermissionAsync(Guid id, SetDatabaseContextPermissionDto input)
    {
        var context = await _repository.GetAsync(id);
        var providerKey = await NormalizeProviderKeyAsync(input.ProviderName, input.ProviderKey);

        var grant = await _permissionRepository.FirstOrDefaultAsync(x =>
            x.DatabaseContextId == id && x.ProviderName == input.ProviderName && x.ProviderKey == providerKey);
        if (grant == null)
        {
            grant = new DatabaseContextPermission(GuidGenerator.Create(), id, input.ProviderName, providerKey);
            grant.Update(input.AllowedOperations, input.CanExecuteQueries, input.CanExportResults, input.CanApprove, input.CanViewSensitiveData);
            await _permissionRepository.InsertAsync(grant, autoSave: true);
        }
        else
        {
            grant.Update(input.AllowedOperations, input.CanExecuteQueries, input.CanExportResults, input.CanApprove, input.CanViewSensitiveData);
            await _permissionRepository.UpdateAsync(grant, autoSave: true);
        }

        await _manager.WriteHistoryAsync(context, DatabaseContextChangeType.PermissionChanged,
            $"{input.ProviderName}:{providerKey} => ops={input.AllowedOperations}, queries={input.CanExecuteQueries}, export={input.CanExportResults}, approve={input.CanApprove}, sensitive={input.CanViewSensitiveData}");
        return grant.ToDto();
    }

    [Authorize(SupportalPermissions.DatabaseContexts.ManagePermissions)]
    public virtual async Task DeletePermissionAsync(Guid id, Guid permissionId)
    {
        var context = await _repository.GetAsync(id);
        var grant = await _permissionRepository.GetAsync(permissionId);
        if (grant.DatabaseContextId != id)
        {
            throw new BusinessException(SupportalErrorCodes.ContextMismatch);
        }

        await _permissionRepository.DeleteAsync(grant);
        await _manager.WriteHistoryAsync(context, DatabaseContextChangeType.PermissionChanged, $"{grant.ProviderName}:{grant.ProviderKey} => removed");
    }

    private async Task<string> NormalizeProviderKeyAsync(string providerName, string providerKey)
    {
        if (providerName == PermissionGrantProviderNames.Role)
        {
            return providerKey;
        }

        // Users can be granted by id or user name; the grant is always stored by id.
        if (Guid.TryParse(providerKey, out var userId))
        {
            _ = await _userRepository.FindAsync(userId)
                ?? throw new UserFriendlyException(L["Supportal:UserNotFound", providerKey]);
            return userId.ToString();
        }

        var user = await _userRepository.FindByNormalizedUserNameAsync(providerKey.ToUpperInvariant())
                   ?? throw new UserFriendlyException(L["Supportal:UserNotFound", providerKey]);
        return user.Id.ToString();
    }

    private async Task<DatabaseContextDto> ChangeStateAsync(Guid id, Action<DatabaseContext> change, DatabaseContextChangeType changeType, string? comment)
    {
        var context = await _repository.GetAsync(id);
        change(context);
        await _repository.UpdateAsync(context, autoSave: true);
        await _manager.WriteHistoryAsync(context, changeType, comment);
        return context.ToDto();
    }

    private static void Apply(DatabaseContext context, CreateUpdateDatabaseContextDto input)
    {
        context.SetDescription(input.Description);
        context.SetExecutionLimits(input.ConnectionTimeoutSeconds, input.CommandTimeoutSeconds, input.MaxQueryExecutionSeconds,
            input.MaxResultRows, input.DefaultPageSize, input.MaxAffectedRecords);
        context.SetSecretReference(SecretPurpose.Read, input.ReadSecretReference);
        context.SetSecretReference(SecretPurpose.Write, input.WriteSecretReference);
    }
}
