using Microsoft.AspNetCore.Authorization;
using Supportal.Auditing;
using Supportal.Metadata;
using Supportal.Permissions;
using Supportal.TargetDatabases;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;

namespace Supportal.DatabaseContexts;

[Authorize(SupportalPermissions.DatabaseContexts.Select)]
public class ContextSelectionAppService : SupportalAppService, IContextSelectionAppService
{
    private readonly IRepository<DatabaseContext, Guid> _repository;
    private readonly IDatabasePermissionValidator _permissionValidator;
    private readonly SupportalAuditWriter _auditWriter;
    private readonly IPermissionChecker _permissionChecker;

    public ContextSelectionAppService(
        IRepository<DatabaseContext, Guid> repository,
        IDatabasePermissionValidator permissionValidator,
        SupportalAuditWriter auditWriter,
        IPermissionChecker permissionChecker)
    {
        _permissionChecker = permissionChecker;
        _repository = repository;
        _permissionValidator = permissionValidator;
        _auditWriter = auditWriter;
    }

    public virtual async Task<ListResultDto<SelectableDatabaseContextDto>> GetAvailableAsync()
    {
        var ids = await _permissionValidator.GetAccessibleContextIdsAsync();
        if (ids.Count == 0)
        {
            return new ListResultDto<SelectableDatabaseContextDto>();
        }

        var contexts = await _repository.GetListAsync(c => ids.Contains(c.Id) && c.Status == DatabaseContextStatus.Active);
        var result = new List<SelectableDatabaseContextDto>();
        foreach (var context in contexts.OrderBy(c => c.ApplicationName).ThenBy(c => c.Environment).ThenBy(c => c.Name))
        {
            result.Add(await ToSelectableAsync(context));
        }

        return new ListResultDto<SelectableDatabaseContextDto>(result);
    }

    /// <summary>
    /// Validates that the user may use the context and records the selection. The UI keeps the id, but every
    /// subsequent call re-validates it, so a tampered id gains nothing.
    /// </summary>
    public virtual async Task<SelectableDatabaseContextDto> SelectAsync(Guid id)
    {
        try
        {
            await _permissionValidator.CheckAsync(id, ContextCapability.Select);
        }
        catch (Exception)
        {
            await _auditWriter.WriteAccessAsync(DataAccessType.AccessDenied, OperationOutcome.Denied, id, details: "Context selection denied.");
            throw;
        }

        var context = await _repository.FindAsync(id);
        if (context == null || !context.IsUsable)
        {
            throw new BusinessException(SupportalErrorCodes.ContextNotActive).WithData("code", context?.Code ?? "?");
        }

        await _auditWriter.WriteAccessAsync(DataAccessType.ContextSelected, OperationOutcome.Succeeded, context.Id,
            context.Name, context.ApplicationName, context.Environment);
        return await ToSelectableAsync(context);
    }

    private async Task<SelectableDatabaseContextDto> ToSelectableAsync(DatabaseContext context)
    {
        var access = await _permissionValidator.GetAccessAsync(context.Id);
        var granted = await _permissionChecker.IsGrantedAsync(new[]
        {
            SupportalPermissions.Records.View, SupportalPermissions.Records.Create, SupportalPermissions.Records.Update,
            SupportalPermissions.Records.Delete, SupportalPermissions.Queries.Execute, SupportalPermissions.Queries.Export,
            SupportalPermissions.DataCorrection.Approve, SupportalPermissions.Records.ViewSensitive
        });
        bool G(string name) => granted.Result.TryGetValue(name, out var r) && r == PermissionGrantResult.Granted;

        return new SelectableDatabaseContextDto
        {
            Id = context.Id,
            Code = context.Code,
            Name = context.Name,
            Description = context.Description,
            ApplicationName = context.ApplicationName,
            Environment = context.Environment,
            ProviderType = context.ProviderType,
            Availability = context.Availability,
            IsProduction = context.IsProduction,
            IsWriteDisabled = context.IsWriteDisabled,
            DisplayPath = context.DisplayPath,
            CanBrowse = G(SupportalPermissions.Records.View) && access.Allows(RecordOperation.View),
            CanCreate = G(SupportalPermissions.Records.Create) && access.Allows(RecordOperation.Create),
            CanUpdate = G(SupportalPermissions.Records.Update) && access.Allows(RecordOperation.Update),
            CanDelete = G(SupportalPermissions.Records.Delete) && access.Allows(RecordOperation.Delete),
            CanExecuteQueries = G(SupportalPermissions.Queries.Execute) && access.CanExecuteQueries,
            CanExport = G(SupportalPermissions.Queries.Export) && access.CanExport,
            CanApprove = G(SupportalPermissions.DataCorrection.Approve) && access.CanApprove,
            CanViewSensitive = G(SupportalPermissions.Records.ViewSensitive) && access.CanViewSensitive
        };
    }
}
