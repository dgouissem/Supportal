using System.Text.Json;
using Supportal.Corrections;
using Supportal.Queries;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace Supportal.DatabaseContexts;

public class DatabaseContextManager : SupportalDomainService
{
    private readonly IRepository<DatabaseContext, Guid> _contextRepository;
    private readonly IRepository<DatabaseContextConfigurationHistory, Guid> _historyRepository;
    private readonly IRepository<DataCorrectionRequest, Guid> _correctionRepository;
    private readonly IRepository<QueryExecutionLog, Guid> _executionLogRepository;
    private readonly IRepository<Auditing.DataModificationAuditLog, Guid> _modificationLogRepository;
    private readonly IRepository<Auditing.DatabaseAccessAuditLog, Guid> _accessLogRepository;

    public DatabaseContextManager(
        IRepository<DatabaseContext, Guid> contextRepository,
        IRepository<DatabaseContextConfigurationHistory, Guid> historyRepository,
        IRepository<DataCorrectionRequest, Guid> correctionRepository,
        IRepository<QueryExecutionLog, Guid> executionLogRepository,
        IRepository<Auditing.DataModificationAuditLog, Guid> modificationLogRepository,
        IRepository<Auditing.DatabaseAccessAuditLog, Guid> accessLogRepository)
    {
        _contextRepository = contextRepository;
        _historyRepository = historyRepository;
        _correctionRepository = correctionRepository;
        _executionLogRepository = executionLogRepository;
        _modificationLogRepository = modificationLogRepository;
        _accessLogRepository = accessLogRepository;
    }

    public virtual async Task<DatabaseContext> CreateAsync(
        string code,
        string name,
        string applicationName,
        DatabaseEnvironment environment,
        DatabaseProviderType providerType,
        string serverIdentifier,
        string databaseName)
    {
        if (await _contextRepository.AnyAsync(x => x.Code == code))
        {
            throw new BusinessException(SupportalErrorCodes.ContextCodeAlreadyExists).WithData("code", code);
        }

        return new DatabaseContext(GuidGenerator.Create(), code, name, applicationName, environment, providerType, serverIdentifier, databaseName);
    }

    /// <summary>Contexts with any audit, correction or execution history are archived, never physically deleted.</summary>
    public virtual async Task EnsureCanDeleteAsync(DatabaseContext context)
    {
        var hasHistory =
            await _correctionRepository.AnyAsync(x => x.DatabaseContextId == context.Id) ||
            await _executionLogRepository.AnyAsync(x => x.DatabaseContextId == context.Id) ||
            await _modificationLogRepository.AnyAsync(x => x.DatabaseContextId == context.Id) ||
            await _accessLogRepository.AnyAsync(x => x.DatabaseContextId == context.Id);

        if (hasHistory)
        {
            throw new BusinessException(SupportalErrorCodes.ContextHasHistoryCannotDelete).WithData("code", context.Code);
        }
    }

    public virtual async Task WriteHistoryAsync(DatabaseContext context, DatabaseContextChangeType changeType, string? comment = null)
    {
        var snapshot = JsonSerializer.Serialize(new
        {
            context.Code,
            context.Name,
            context.Description,
            context.ApplicationName,
            Environment = context.Environment.ToString(),
            Provider = context.ProviderType.ToString(),
            context.ServerIdentifier,
            context.DatabaseName,
            Status = context.Status.ToString(),
            context.IsWriteDisabled,
            context.ConnectionTimeoutSeconds,
            context.CommandTimeoutSeconds,
            context.MaxQueryExecutionSeconds,
            context.MaxResultRows,
            context.DefaultPageSize,
            context.MaxAffectedRecords,
            // Secret references are pointers into the vault, never secret values.
            SecretReferences = context.SecretReferences.Select(s => new { Purpose = s.Purpose.ToString(), s.SecretName })
        });

        await _historyRepository.InsertAsync(new DatabaseContextConfigurationHistory(
            GuidGenerator.Create(),
            context.Id,
            context.ConfigurationVersion,
            changeType,
            CurrentUser.UserName,
            snapshot,
            comment));
    }
}
