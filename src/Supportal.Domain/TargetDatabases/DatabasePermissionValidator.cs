using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.Permissions;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace Supportal.TargetDatabases;

/// <summary>
/// Combines global ABP permissions with per-context grants (user + roles) and optional per-table grants.
/// Evaluated on the backend for every request; the UI's selected context is never trusted on its own.
/// </summary>
public class DatabasePermissionValidator : IDatabasePermissionValidator, IScopedDependency
{
    private readonly ICurrentUser _currentUser;
    private readonly IPermissionChecker _permissionChecker;
    private readonly IRepository<DatabaseContextPermission, Guid> _grantRepository;
    private readonly Dictionary<(Guid? UserId, Guid ContextId), ContextAccess> _cache = new();

    public DatabasePermissionValidator(
        ICurrentUser currentUser,
        IPermissionChecker permissionChecker,
        IRepository<DatabaseContextPermission, Guid> grantRepository)
    {
        _currentUser = currentUser;
        _permissionChecker = permissionChecker;
        _grantRepository = grantRepository;
    }

    public virtual async Task<ContextAccess> GetAccessAsync(Guid contextId)
    {
        // Keyed by user as well: CurrentUser.Change can switch identity inside one scope.
        if (_cache.TryGetValue((_currentUser.Id, contextId), out var cached))
        {
            return cached;
        }

        if (!_currentUser.IsAuthenticated || _currentUser.Id == null)
        {
            return ContextAccess.None(contextId);
        }

        var userKey = _currentUser.Id.Value.ToString();
        var roles = _currentUser.Roles;
        var grants = await _grantRepository.GetListAsync(g =>
            g.DatabaseContextId == contextId &&
            ((g.ProviderName == PermissionGrantProviderNames.User && g.ProviderKey == userKey) ||
             (g.ProviderName == PermissionGrantProviderNames.Role && roles.Contains(g.ProviderKey))));

        var access = grants.Count == 0
            ? ContextAccess.None(contextId)
            : new ContextAccess
            {
                ContextId = contextId,
                HasAccess = true,
                Operations = grants.Aggregate(TableOperations.None, (acc, g) => acc | g.AllowedOperations),
                CanExecuteQueries = grants.Any(g => g.CanExecuteQueries),
                CanExport = grants.Any(g => g.CanExportResults),
                CanApprove = grants.Any(g => g.CanApprove),
                // Sensitive data needs both the context grant and the global permission, everywhere it is checked.
                CanViewSensitive = grants.Any(g => g.CanViewSensitiveData)
                                   && await _permissionChecker.IsGrantedAsync(SupportalPermissions.Records.ViewSensitive),
                UserId = _currentUser.Id,
                Roles = roles
            };

        _cache[(_currentUser.Id, contextId)] = access;
        return access;
    }

    public virtual async Task<IReadOnlyList<Guid>> GetAccessibleContextIdsAsync()
    {
        if (!_currentUser.IsAuthenticated || _currentUser.Id == null)
        {
            return Array.Empty<Guid>();
        }

        var userKey = _currentUser.Id.Value.ToString();
        var roles = _currentUser.Roles;
        var grants = await _grantRepository.GetListAsync(g =>
            (g.ProviderName == PermissionGrantProviderNames.User && g.ProviderKey == userKey) ||
            (g.ProviderName == PermissionGrantProviderNames.Role && roles.Contains(g.ProviderKey)));
        return grants.Select(g => g.DatabaseContextId).Distinct().ToList();
    }

    public virtual async Task<ContextAccess> CheckAsync(Guid contextId, ContextCapability capability)
    {
        var globalPermission = capability switch
        {
            ContextCapability.Select => SupportalPermissions.DatabaseContexts.Select,
            ContextCapability.Browse => SupportalPermissions.Records.View,
            ContextCapability.ExecuteQueries => SupportalPermissions.Queries.Execute,
            ContextCapability.Export => SupportalPermissions.Queries.Export,
            ContextCapability.Create => SupportalPermissions.Records.Create,
            ContextCapability.Update => SupportalPermissions.Records.Update,
            ContextCapability.Delete => SupportalPermissions.Records.Delete,
            ContextCapability.Approve => SupportalPermissions.DataCorrection.Approve,
            ContextCapability.ViewSensitive => SupportalPermissions.Records.ViewSensitive,
            _ => throw new ArgumentOutOfRangeException(nameof(capability))
        };

        if (!await _permissionChecker.IsGrantedAsync(globalPermission))
        {
            throw new AbpAuthorizationException(code: AbpAuthorizationErrorCodes.GivenPolicyHasNotGrantedWithPolicyName)
                .WithData("PolicyName", globalPermission);
        }

        var access = await GetAccessAsync(contextId);
        var allowed = access.HasAccess && capability switch
        {
            ContextCapability.Select => true,
            ContextCapability.Browse => access.Allows(RecordOperation.View),
            ContextCapability.ExecuteQueries => access.CanExecuteQueries,
            ContextCapability.Export => access.CanExport,
            ContextCapability.Create => access.Allows(RecordOperation.Create),
            ContextCapability.Update => access.Allows(RecordOperation.Update),
            ContextCapability.Delete => access.Allows(RecordOperation.Delete),
            ContextCapability.Approve => access.CanApprove,
            ContextCapability.ViewSensitive => access.CanViewSensitive,
            _ => false
        };

        if (!allowed)
        {
            // Same error whether the context exists or not, to avoid leaking which ids are valid.
            throw new BusinessException(SupportalErrorCodes.ContextAccessDenied).WithData("capability", capability);
        }

        return access;
    }

    public virtual async Task CheckTableAsync(ContextAccess access, AuthorizedTable table, RecordOperation operation)
    {
        if (!await IsTableAllowedAsync(access, table, operation))
        {
            throw new BusinessException(operation == RecordOperation.View ? SupportalErrorCodes.TableNotAuthorized : SupportalErrorCodes.OperationNotAllowed)
                .WithData("table", table.QualifiedName)
                .WithData("operation", operation);
        }
    }

    public virtual Task<bool> IsTableAllowedAsync(ContextAccess access, AuthorizedTable table, RecordOperation operation)
    {
        if (!access.HasAccess || access.ContextId != table.DatabaseContextId || !table.IsEnabled || table.IsDeleted)
        {
            return Task.FromResult(false);
        }

        if (!table.Allows(operation) || !access.Allows(operation))
        {
            return Task.FromResult(false);
        }

        if (table.OperationPermissions.Count == 0)
        {
            return Task.FromResult(true);
        }

        var userKey = access.UserId?.ToString();
        var flag = operation.ToFlag();
        var granted = table.OperationPermissions.Any(p =>
            (p.AllowedOperations & flag) != 0 &&
            ((p.ProviderName == PermissionGrantProviderNames.User && p.ProviderKey == userKey) ||
             (p.ProviderName == PermissionGrantProviderNames.Role && access.Roles.Contains(p.ProviderKey))));
        return Task.FromResult(granted);
    }
}
