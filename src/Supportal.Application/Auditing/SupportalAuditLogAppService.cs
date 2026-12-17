using Microsoft.AspNetCore.Authorization;
using Supportal.Permissions;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;

namespace Supportal.Auditing;

/// <summary>Read-only. Audit entities have no update/delete paths in the application layer.</summary>
[Authorize(SupportalPermissions.AuditLogs)]
public class SupportalAuditLogAppService : SupportalAppService, ISupportalAuditLogAppService
{
    private readonly IRepository<DataModificationAuditLog, Guid> _modificationRepository;
    private readonly IRepository<DatabaseAccessAuditLog, Guid> _accessRepository;

    public SupportalAuditLogAppService(
        IRepository<DataModificationAuditLog, Guid> modificationRepository,
        IRepository<DatabaseAccessAuditLog, Guid> accessRepository)
    {
        _modificationRepository = modificationRepository;
        _accessRepository = accessRepository;
    }

    public virtual async Task<PagedResultDto<DataModificationAuditLogDto>> GetModificationLogsAsync(GetAuditLogsInput input)
    {
        var query = (await _modificationRepository.GetQueryableAsync())
            .WhereIf(!input.UserName.IsNullOrWhiteSpace(), x => x.UserName == input.UserName)
            .WhereIf(input.StartTime.HasValue, x => x.CreationTime >= input.StartTime)
            .WhereIf(input.EndTime.HasValue, x => x.CreationTime <= input.EndTime)
            .WhereIf(!input.ApplicationName.IsNullOrWhiteSpace(), x => x.ApplicationName == input.ApplicationName)
            .WhereIf(input.DatabaseContextId.HasValue, x => x.DatabaseContextId == input.DatabaseContextId)
            .WhereIf(input.Environment.HasValue, x => x.Environment == input.Environment)
            .WhereIf(!input.SchemaName.IsNullOrWhiteSpace(), x => x.SchemaName == input.SchemaName)
            .WhereIf(!input.TableName.IsNullOrWhiteSpace(), x => x.TableName == input.TableName)
            .WhereIf(!input.RecordKey.IsNullOrWhiteSpace(), x => x.RecordKey != null && x.RecordKey.Contains(input.RecordKey!))
            .WhereIf(input.Operation.HasValue, x => x.Operation == input.Operation)
            .WhereIf(input.Outcome.HasValue, x => x.Outcome == input.Outcome)
            .WhereIf(!input.IncidentReference.IsNullOrWhiteSpace(), x => x.IncidentReference == input.IncidentReference!.ToUpper());

        var total = await AsyncExecuter.CountAsync(query);
        var items = await AsyncExecuter.ToListAsync(query.OrderByDescending(x => x.CreationTime).Skip(input.SkipCount).Take(input.MaxResultCount));
        return new PagedResultDto<DataModificationAuditLogDto>(total, items.Select(x => x.ToDto()).ToList());
    }

    public virtual async Task<PagedResultDto<DatabaseAccessAuditLogDto>> GetAccessLogsAsync(GetAuditLogsInput input)
    {
        var query = (await _accessRepository.GetQueryableAsync())
            .WhereIf(!input.UserName.IsNullOrWhiteSpace(), x => x.UserName == input.UserName)
            .WhereIf(input.StartTime.HasValue, x => x.CreationTime >= input.StartTime)
            .WhereIf(input.EndTime.HasValue, x => x.CreationTime <= input.EndTime)
            .WhereIf(!input.ApplicationName.IsNullOrWhiteSpace(), x => x.ApplicationName == input.ApplicationName)
            .WhereIf(input.DatabaseContextId.HasValue, x => x.DatabaseContextId == input.DatabaseContextId)
            .WhereIf(input.Environment.HasValue, x => x.Environment == input.Environment)
            .WhereIf(!input.SchemaName.IsNullOrWhiteSpace(), x => x.SchemaName == input.SchemaName)
            .WhereIf(!input.TableName.IsNullOrWhiteSpace(), x => x.TableName == input.TableName)
            .WhereIf(!input.RecordKey.IsNullOrWhiteSpace(), x => x.RecordKey != null && x.RecordKey.Contains(input.RecordKey!))
            .WhereIf(input.AccessType.HasValue, x => x.AccessType == input.AccessType)
            .WhereIf(input.Outcome.HasValue, x => x.Outcome == input.Outcome);

        var total = await AsyncExecuter.CountAsync(query);
        var items = await AsyncExecuter.ToListAsync(query.OrderByDescending(x => x.CreationTime).Skip(input.SkipCount).Take(input.MaxResultCount));
        return new PagedResultDto<DatabaseAccessAuditLogDto>(total, items.Select(x => x.ToDto()).ToList());
    }
}
