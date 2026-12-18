using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Supportal.Localization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Supportal.Auditing;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.Queries;
using Supportal.Safety;
using Supportal.TargetDatabases;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace Supportal.Corrections;

public sealed record PreparedCorrection(DataCorrectionRequest Request, RiskAssessment Risk);

/// <summary>
/// Prepares, classifies, approves and executes data corrections. All writes to target databases go through here,
/// whether they come from the Data Explorer (immediate low/medium risk changes) or the Data Correction Center.
/// </summary>
public class DataCorrectionManager : SupportalDomainService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private readonly IRepository<DataCorrectionRequest, Guid> _requestRepository;
    private readonly IRepository<DatabaseContext, Guid> _contextRepository;
    private readonly IRepository<AuthorizedTable, Guid> _tableRepository;
    private readonly IRepository<AuthorizedSchema, Guid> _schemaRepository;
    private readonly IRepository<PredefinedQuery, Guid> _queryRepository;
    private readonly IDatabaseContextResolver _contextResolver;
    private readonly IDatabasePermissionValidator _permissionValidator;
    private readonly IDatabaseRecordManager _recordManager;
    private readonly IDatabaseQueryExecutor _queryExecutor;
    private readonly RiskClassifier _riskClassifier;
    private readonly WriteSafetyChecker _writeSafetyChecker;
    private readonly IncidentReferenceValidator _incidentValidator;
    private readonly SupportalAuditWriter _auditWriter;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public DataCorrectionManager(
        IRepository<DataCorrectionRequest, Guid> requestRepository,
        IRepository<DatabaseContext, Guid> contextRepository,
        IRepository<AuthorizedTable, Guid> tableRepository,
        IRepository<AuthorizedSchema, Guid> schemaRepository,
        IRepository<PredefinedQuery, Guid> queryRepository,
        IDatabaseContextResolver contextResolver,
        IDatabasePermissionValidator permissionValidator,
        IDatabaseRecordManager recordManager,
        IDatabaseQueryExecutor queryExecutor,
        RiskClassifier riskClassifier,
        WriteSafetyChecker writeSafetyChecker,
        IncidentReferenceValidator incidentValidator,
        SupportalAuditWriter auditWriter,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _requestRepository = requestRepository;
        _contextRepository = contextRepository;
        _tableRepository = tableRepository;
        _schemaRepository = schemaRepository;
        _queryRepository = queryRepository;
        _contextResolver = contextResolver;
        _permissionValidator = permissionValidator;
        _recordManager = recordManager;
        _queryExecutor = queryExecutor;
        _riskClassifier = riskClassifier;
        _writeSafetyChecker = writeSafetyChecker;
        _incidentValidator = incidentValidator;
        _auditWriter = auditWriter;
        _unitOfWorkManager = unitOfWorkManager;
    }

    // ------------------------------------------------------------------ preparation

    /// <summary>
    /// Builds a correction for one record: validates context, permissions, table, columns, key and values,
    /// reads the current row to capture old values, and computes the risk. Nothing is written to the target.
    /// </summary>
    public virtual async Task<PreparedCorrection> PrepareRecordChangeAsync(
        Guid contextId,
        Guid tableId,
        CorrectionOperationType operation,
        IDictionary<string, string?>? recordKey,
        IDictionary<string, string?>? newValues,
        string? incidentReference,
        string? justification,
        CancellationToken cancellationToken = default)
    {
        if (operation == CorrectionOperationType.ExecuteQuery)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionInvalidState);
        }

        var recordOperation = ToRecordOperation(operation);
        var access = await _permissionValidator.CheckAsync(contextId, ToCapability(recordOperation));
        var context = await _contextRepository.GetAsync(contextId);
        await _writeSafetyChecker.EnsureWritesAllowedAsync(context);
        var incident = await _incidentValidator.ValidateAsync(incidentReference);

        var table = await GetAuthorizedTableAsync(contextId, tableId);
        await _permissionValidator.CheckTableAsync(access, table, recordOperation);

        var request = new DataCorrectionRequest(
            GuidGenerator.Create(), context, operation, CurrentUser.GetId(), CurrentUser.UserName,
            incident, string.IsNullOrWhiteSpace(justification) ? "-" : justification.Trim());

        // Reads of the current row use read credentials; nothing is modified during preparation.
        var resolvedRead = await _contextResolver.ResolveAsync(contextId, DatabaseAccessIntent.Read, cancellationToken);
        string? keyJson = null;
        string? tokensJson = null;
        var details = new List<DataCorrectionDetail>();

        if (operation == CorrectionOperationType.Create)
        {
            var values = ValidateNewValues(table, newValues, forCreate: true, access);
            foreach (var (column, value) in values)
            {
                details.Add(new DataCorrectionDetail(GuidGenerator.Create(), request.Id, column.ColumnName, null, value, column.IsSensitive));
            }

            var keyFromValues = table.PrimaryKeyColumns
                .Where(c => !c.IsIdentity)
                .ToDictionary(c => c.ColumnName, c => values.FirstOrDefault(v => v.Column == c).Value);
            keyJson = keyFromValues.Count > 0 ? SerializeKey(keyFromValues) : null;
        }
        else
        {
            var (key, canonicalKey) = ParseKey(table, recordKey);
            keyJson = SerializeKey(canonicalKey);
            var current = await _recordManager.GetAsync(resolvedRead, TableDescriptor.ForWrite(table), key, cancellationToken)
                          ?? throw new BusinessException(SupportalErrorCodes.RecordNotFound);

            var tokens = table.Columns
                .Where(c => c.IsConcurrencyToken && !c.IsPrimaryKey)
                .ToDictionary(c => c.ColumnName, c => ColumnValueConverter.ToInvariantString(current.GetValueOrDefault(c.ColumnName)));
            tokensJson = tokens.Count > 0 ? SerializeKey(tokens) : null;

            if (operation == CorrectionOperationType.Update)
            {
                var values = ValidateNewValues(table, newValues, forCreate: false, access);
                foreach (var (column, value) in values)
                {
                    var oldValue = ColumnValueConverter.ToInvariantString(current.GetValueOrDefault(column.ColumnName));
                    if (!string.Equals(oldValue, value, StringComparison.Ordinal))
                    {
                        details.Add(new DataCorrectionDetail(GuidGenerator.Create(), request.Id, column.ColumnName, oldValue, value, column.IsSensitive));
                    }
                }

                if (details.Count == 0)
                {
                    throw new BusinessException(SupportalErrorCodes.CorrectionNoChanges);
                }
            }
            else
            {
                // Delete: keep a snapshot of every visible column for the before/after view and the audit trail.
                foreach (var column in table.VisibleColumns)
                {
                    var oldValue = ColumnValueConverter.ToInvariantString(current.GetValueOrDefault(column.ColumnName));
                    details.Add(new DataCorrectionDetail(GuidGenerator.Create(), request.Id, column.ColumnName, oldValue, null, column.IsSensitive));
                }
            }
        }

        request.SetRecordTarget(table, keyJson, details, tokensJson);
        var risk = await ClassifyAsync(context, operation, table.RiskLevel, table.AlwaysRequireApproval, table.MaxAffectedRecords);
        return new PreparedCorrection(request, risk);
    }

    /// <summary>Prepares the execution of an approved modification query from the catalog.</summary>
    public virtual async Task<PreparedCorrection> PrepareQueryExecutionAsync(
        Guid contextId,
        Guid queryId,
        IDictionary<string, string?>? parameters,
        string? incidentReference,
        string? justification)
    {
        await _permissionValidator.CheckAsync(contextId, ContextCapability.ExecuteQueries);
        await _permissionValidator.CheckAsync(contextId, ContextCapability.Update);
        var context = await _contextRepository.GetAsync(contextId);
        await _writeSafetyChecker.EnsureWritesAllowedAsync(context);
        var incident = await _incidentValidator.ValidateAsync(incidentReference);

        var query = await GetRunnableQueryAsync(contextId, queryId, QueryKind.Modification);
        var version = query.CurrentVersion!;
        var bound = QueryParameterBinder.Bind(version, parameters);
        var parametersJson = JsonSerializer.Serialize(
            bound.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(kv => kv.Key, kv => ColumnValueConverter.ToInvariantString(kv.Value)),
            JsonOptions);

        var request = new DataCorrectionRequest(
            GuidGenerator.Create(), context, CorrectionOperationType.ExecuteQuery, CurrentUser.GetId(), CurrentUser.UserName,
            incident, string.IsNullOrWhiteSpace(justification) ? "-" : justification.Trim());
        request.SetQueryTarget(query.Id, version.VersionNumber, parametersJson);

        var risk = await ClassifyAsync(context, CorrectionOperationType.ExecuteQuery, query.RiskLevel, false, int.MaxValue);
        return new PreparedCorrection(request, risk);
    }

    public virtual async Task<RiskAssessment> ClassifyAsync(DatabaseContext context, CorrectionOperationType operation, RiskLevel baseRisk, bool alwaysApprove, int objectMax)
    {
        var globalMax = await _writeSafetyChecker.GetGlobalMaxAffectedRecordsAsync();
        return await _riskClassifier.ClassifyAsync(context, operation, baseRisk, alwaysApprove, objectMax, globalMax);
    }

    /// <summary>Classifies a prepared request against the current context and object policy, without changing it.</summary>
    public virtual async Task<RiskAssessment> AssessAsync(DataCorrectionRequest request)
    {
        var context = await _contextRepository.GetAsync(request.DatabaseContextId);
        if (request.Operation == CorrectionOperationType.ExecuteQuery)
        {
            var query = await _queryRepository.GetAsync(request.PredefinedQueryId!.Value);
            return await ClassifyAsync(context, request.Operation, query.RiskLevel, false, int.MaxValue);
        }

        var table = await _tableRepository.GetAsync(request.AuthorizedTableId!.Value);
        return await ClassifyAsync(context, request.Operation, table.RiskLevel, table.AlwaysRequireApproval, table.MaxAffectedRecords);
    }

    /// <summary>
    /// Submits a request with an assessment from <see cref="AssessAsync"/>. Callers check confirmation between the two,
    /// so a refused confirmation leaves the request untouched.
    /// </summary>
    public virtual async Task SubmitAsync(DataCorrectionRequest request, RiskAssessment risk)
    {
        var context = await _contextRepository.GetAsync(request.DatabaseContextId);
        await _writeSafetyChecker.EnsureWritesAllowedAsync(context);
        if (request.ContextConfigurationVersion != context.ConfigurationVersion)
        {
            request.RebindToContext(context);
        }

        request.Submit(risk.RiskLevel, risk.RequiresApproval);
        await _incidentValidator.TrackUsageAsync(request.IncidentReference);
    }

    // ------------------------------------------------------------------ approval

    public virtual async Task ApproveAsync(DataCorrectionRequest request, string? comment)
    {
        await _permissionValidator.CheckAsync(request.DatabaseContextId, ContextCapability.Approve);
        request.Approve(CurrentUser.GetId(), CurrentUser.UserName, comment, Clock.Now);
    }

    public virtual async Task RejectAsync(DataCorrectionRequest request, string? comment)
    {
        await _permissionValidator.CheckAsync(request.DatabaseContextId, ContextCapability.Approve);
        request.Reject(CurrentUser.GetId(), CurrentUser.UserName, comment, Clock.Now);
    }

    // ------------------------------------------------------------------ execution

    /// <summary>
    /// Executes an approved request against its bound context. Runs in three steps so the Supportal database
    /// always reflects what happened on the target: mark Executing (committed), write to the target, record the outcome.
    /// Non-idempotent writes are never retried automatically.
    /// </summary>
    public virtual async Task<DataCorrectionRequest> ExecuteAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        if (_unitOfWorkManager.Current?.Options.IsTransactional == true)
        {
            // Each step below commits on its own. Inside an ambient transaction they would not see each other.
            throw new AbpException("Corrections must be executed outside a transactional unit of work.");
        }

        DatabaseContext context;
        DataCorrectionRequest request;

        // Step 1: validate and lock the request in its own transaction.
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            request = await _requestRepository.GetAsync(requestId, includeDetails: true, cancellationToken);
            context = await _contextRepository.GetAsync(request.DatabaseContextId, cancellationToken: cancellationToken);

            var capability = request.Operation == CorrectionOperationType.ExecuteQuery
                ? ContextCapability.Update
                : ToCapability(ToRecordOperation(request.Operation));
            await _permissionValidator.CheckAsync(request.DatabaseContextId, capability);

            // Kill switches apply at execution time too, so an approval granted before an incident cannot run during it.
            // The request stays Approved and can run once writes are re-enabled.
            await _writeSafetyChecker.EnsureWritesAllowedAsync(context);

            try
            {
                request.StartExecution(context.ConfigurationVersion, CurrentUser.GetId());
            }
            catch (BusinessException ex) when (ex.Code is SupportalErrorCodes.ContextConfigurationChanged or SupportalErrorCodes.CorrectionApprovalInvalidated)
            {
                await _requestRepository.UpdateAsync(request, cancellationToken: cancellationToken);
                await uow.CompleteAsync(cancellationToken);
                throw;
            }

            await _requestRepository.UpdateAsync(request, autoSave: true, cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        int affected = 0;
        string? error = null;
        string? previousJson = null;
        string? newJson = null;
        try
        {
            var resolved = await _contextResolver.ResolveAsync(request.DatabaseContextId, DatabaseAccessIntent.Write, cancellationToken);
            if (resolved.ConfigurationVersion != request.ContextConfigurationVersion)
            {
                throw new BusinessException(SupportalErrorCodes.ContextConfigurationChanged);
            }

            (affected, previousJson, newJson) = request.Operation == CorrectionOperationType.ExecuteQuery
                ? await ExecuteQueryCorrectionAsync(resolved, context, request, cancellationToken)
                : await ExecuteRecordCorrectionAsync(resolved, request, cancellationToken);
        }
        catch (Exception ex)
        {
            error = DescribeError(ex);
            Logger.LogException(ex);
        }

        // Step 3: persist the outcome and audit it.
        using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true))
        {
            request = await _requestRepository.GetAsync(requestId, includeDetails: true, cancellationToken);
            if (error == null)
            {
                request.MarkExecuted(affected, Clock.Now, _auditWriter.CorrelationId);
            }
            else
            {
                request.MarkFailed(error, Clock.Now, _auditWriter.CorrelationId);
            }

            await _requestRepository.UpdateAsync(request, cancellationToken: cancellationToken);
            await uow.CompleteAsync(cancellationToken);
        }

        previousJson ??= DetailsJson(request, old: true);
        newJson ??= DetailsJson(request, old: false);
        await _auditWriter.WriteModificationAsync(
            request, context.ProviderType, error == null ? OperationOutcome.Succeeded : OperationOutcome.Failed,
            previousJson, newJson, error == null ? affected : null, error);

        return request;
    }

    protected virtual async Task<(int, string?, string?)> ExecuteRecordCorrectionAsync(
        ResolvedDatabaseContext resolved,
        DataCorrectionRequest request,
        CancellationToken cancellationToken)
    {
        var access = await _permissionValidator.GetAccessAsync(request.DatabaseContextId);
        var table = await GetAuthorizedTableAsync(request.DatabaseContextId, request.AuthorizedTableId!.Value);
        var operation = ToRecordOperation(request.Operation);
        await _permissionValidator.CheckTableAsync(access, table, operation);
        var descriptor = TableDescriptor.ForWrite(table);

        switch (request.Operation)
        {
            case CorrectionOperationType.Create:
            {
                var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var detail in request.Details)
                {
                    var column = RequireColumn(table, detail.ColumnName);
                    if (!column.CanSetOnCreate)
                    {
                        throw new BusinessException(SupportalErrorCodes.ColumnNotEditable).WithData("column", column.ColumnName);
                    }

                    values[column.ColumnName] = ColumnValueConverter.FromInvariantString(column.DataKind, detail.NewValue, column.ColumnName);
                }

                var inserted = await _recordManager.InsertAsync(resolved, descriptor, values, cancellationToken);
                return (inserted, null, null);
            }
            case CorrectionOperationType.Update:
            {
                var key = KeyFromJson(table, request.RecordKeyJson);
                var newValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                var expected = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var detail in request.Details)
                {
                    var column = RequireColumn(table, detail.ColumnName);
                    if (!column.CanUpdate)
                    {
                        throw new BusinessException(SupportalErrorCodes.ColumnNotEditable).WithData("column", column.ColumnName);
                    }

                    newValues[column.ColumnName] = ColumnValueConverter.FromInvariantString(column.DataKind, detail.NewValue, column.ColumnName);
                    if (ColumnValueConverter.IsComparable(column.DataKind))
                    {
                        expected[column.ColumnName] = ColumnValueConverter.FromInvariantString(column.DataKind, detail.OldValue, column.ColumnName);
                    }
                }

                AddConcurrencyTokens(table, request, expected);
                var updated = await _recordManager.UpdateAsync(resolved, descriptor, key, newValues, expected, 1, cancellationToken);
                if (updated == 0)
                {
                    throw new BusinessException(SupportalErrorCodes.CorrectionConcurrencyConflict);
                }

                return (updated, null, null);
            }
            case CorrectionOperationType.Delete:
            {
                var key = KeyFromJson(table, request.RecordKeyJson);
                var expected = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var detail in request.Details)
                {
                    var column = table.FindColumn(detail.ColumnName);
                    if (column != null && !column.IsPrimaryKey && ColumnValueConverter.IsComparable(column.DataKind) &&
                        (column.MaxLength is null or > 0 and <= 4000))
                    {
                        expected[column.ColumnName] = ColumnValueConverter.FromInvariantString(column.DataKind, detail.OldValue, column.ColumnName);
                    }
                }

                AddConcurrencyTokens(table, request, expected);
                var deleted = await _recordManager.DeleteAsync(resolved, descriptor, key, expected, 1, cancellationToken);
                if (deleted == 0)
                {
                    throw new BusinessException(SupportalErrorCodes.CorrectionConcurrencyConflict);
                }

                return (deleted, null, null);
            }
            default:
                throw new BusinessException(SupportalErrorCodes.CorrectionInvalidState);
        }
    }

    protected virtual async Task<(int, string?, string?)> ExecuteQueryCorrectionAsync(
        ResolvedDatabaseContext resolved,
        DatabaseContext context,
        DataCorrectionRequest request,
        CancellationToken cancellationToken)
    {
        var query = await GetRunnableQueryAsync(request.DatabaseContextId, request.PredefinedQueryId!.Value, QueryKind.Modification);
        var version = query.CurrentVersion!;
        if (version.VersionNumber != request.QueryVersionNumber)
        {
            // The query changed after approval: the approval does not cover the new SQL.
            throw new BusinessException(SupportalErrorCodes.CorrectionApprovalInvalidated);
        }

        var raw = string.IsNullOrEmpty(request.QueryParametersJson)
            ? new Dictionary<string, string?>()
            : JsonSerializer.Deserialize<Dictionary<string, string?>>(request.QueryParametersJson) ?? new();
        var bound = QueryParameterBinder.Bind(version, raw);

        var risk = await ClassifyAsync(context, CorrectionOperationType.ExecuteQuery, query.RiskLevel, false, int.MaxValue);
        var command = new QueryCommand(version.SqlText, version.StoredProcedureName, bound, Math.Min(query.TimeoutSeconds, resolved.MaxQueryExecutionSeconds));
        var affected = await _queryExecutor.ExecuteModificationAsync(resolved, command, risk.MaxAffectedRecords, cancellationToken);
        return (affected, null, request.QueryParametersJson);
    }

    // ------------------------------------------------------------------ helpers

    public virtual async Task<AuthorizedTable> GetAuthorizedTableAsync(Guid contextId, Guid tableId)
    {
        var table = await _tableRepository.FindAsync(tableId, includeDetails: true);
        // Same error for "missing" and "belongs to another context" so ids cannot be probed across contexts.
        if (table == null || table.DatabaseContextId != contextId || !table.IsEnabled)
        {
            throw new BusinessException(SupportalErrorCodes.TableNotAuthorized);
        }

        var schema = await _schemaRepository.FindAsync(table.AuthorizedSchemaId);
        if (schema == null || !schema.IsEnabled || schema.DatabaseContextId != contextId)
        {
            throw new BusinessException(SupportalErrorCodes.SchemaNotAuthorized);
        }

        return table;
    }

    public virtual async Task<PredefinedQuery> GetRunnableQueryAsync(Guid contextId, Guid queryId, QueryKind? expectedKind)
    {
        var query = await _queryRepository.FindAsync(queryId, includeDetails: true);
        if (query == null || query.DatabaseContextId != contextId)
        {
            throw new BusinessException(SupportalErrorCodes.QueryNotFound);
        }

        if (!query.IsActive || query.CurrentVersion is not { Status: QueryVersionStatus.Approved })
        {
            throw new BusinessException(SupportalErrorCodes.QueryNotActive).WithData("code", query.Code);
        }

        if (expectedKind.HasValue && query.Kind != expectedKind)
        {
            throw new BusinessException(expectedKind == QueryKind.ReadOnly
                ? SupportalErrorCodes.QueryModificationRequiresCorrection
                : SupportalErrorCodes.QueryNotActive);
        }

        return query;
    }

    public static (RecordKey Key, Dictionary<string, string?> Canonical) ParseKey(AuthorizedTable table, IDictionary<string, string?>? input)
    {
        var keyColumns = table.PrimaryKeyColumns;
        if (keyColumns.Count == 0)
        {
            throw new BusinessException(SupportalErrorCodes.PrimaryKeyRequired).WithData("table", table.QualifiedName);
        }

        input ??= new Dictionary<string, string?>();
        if (input.Count != keyColumns.Count)
        {
            throw new BusinessException(SupportalErrorCodes.InvalidRecordKey);
        }

        var typed = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var canonical = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in keyColumns)
        {
            var entry = input.FirstOrDefault(kv => string.Equals(kv.Key, column.ColumnName, StringComparison.OrdinalIgnoreCase));
            if (entry.Key == null || entry.Value == null)
            {
                throw new BusinessException(SupportalErrorCodes.InvalidRecordKey);
            }

            var value = ColumnValueConverter.FromInvariantString(column.DataKind, entry.Value, column.ColumnName);
            typed[column.ColumnName] = value;
            canonical[column.ColumnName] = ColumnValueConverter.ToInvariantString(value);
        }

        return (new RecordKey(typed), canonical);
    }

    public static RecordKey KeyFromJson(AuthorizedTable table, string? keyJson)
    {
        var values = string.IsNullOrEmpty(keyJson)
            ? new Dictionary<string, string?>()
            : JsonSerializer.Deserialize<Dictionary<string, string?>>(keyJson) ?? new();
        return ParseKey(table, values).Key;
    }

    /// <summary>Error text stored on the request and in the audit: the error code plus its localized message, never a stack trace.</summary>
    protected virtual string DescribeError(Exception ex)
    {
        if (ex is not BusinessException { Code: not null } be)
        {
            return "Unexpected error while executing the correction.";
        }

        var localizer = LazyServiceProvider.LazyGetRequiredService<IStringLocalizer<SupportalResource>>();
        var text = localizer[be.Code].Value;
        foreach (var key in be.Data.Keys)
        {
            text = text.Replace("{" + key + "}", be.Data[key]?.ToString());
        }

        return $"{be.Code}: {text}";
    }

    /// <summary>Adds the token values captured at preparation to the expected values of an update or delete.</summary>
    private static void AddConcurrencyTokens(AuthorizedTable table, DataCorrectionRequest request, IDictionary<string, object?> expected)
    {
        if (string.IsNullOrEmpty(request.ConcurrencyTokensJson))
        {
            return;
        }

        var tokens = JsonSerializer.Deserialize<Dictionary<string, string?>>(request.ConcurrencyTokensJson) ?? new();
        foreach (var (name, value) in tokens)
        {
            // A token column removed from the allowlist since preparation can no longer be checked: refuse.
            var column = table.FindColumn(name) ?? throw new BusinessException(SupportalErrorCodes.CorrectionConcurrencyConflict);
            expected[column.ColumnName] = ColumnValueConverter.FromInvariantString(column.DataKind, value, column.ColumnName);
        }
    }

    public static string SerializeKey(IDictionary<string, string?> key) =>
        JsonSerializer.Serialize(key.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).ToDictionary(kv => kv.Key, kv => kv.Value), JsonOptions);

    /// <summary>
    /// Validates proposed values: column exists, is editable (or settable on create), the user may see it,
    /// type conversion, nullability, required, max length and the column's validation regex.
    /// Returns the canonical invariant string for each value.
    /// </summary>
    public static List<(AuthorizedColumn Column, string? Value)> ValidateNewValues(
        AuthorizedTable table,
        IDictionary<string, string?>? input,
        bool forCreate,
        ContextAccess access)
    {
        input ??= new Dictionary<string, string?>();
        var result = new List<(AuthorizedColumn, string?)>();
        foreach (var (name, raw) in input)
        {
            var column = table.FindColumn(name)
                         ?? throw new BusinessException(SupportalErrorCodes.ColumnNotAuthorized).WithData("column", name);

            var settable = forCreate ? column.CanSetOnCreate : column.CanUpdate;
            if (!settable || (column.IsSensitive && !access.CanViewSensitive))
            {
                throw new BusinessException(SupportalErrorCodes.ColumnNotEditable).WithData("column", column.ColumnName);
            }

            if (raw == null)
            {
                if (!column.IsNullable || column.IsRequired)
                {
                    throw new BusinessException(SupportalErrorCodes.RequiredValueMissing).WithData("column", column.ColumnName);
                }

                result.Add((column, null));
                continue;
            }

            if (column.DataKind == ColumnDataKind.String)
            {
                if (column.MaxLength is > 0 && raw.Length > column.MaxLength)
                {
                    throw new BusinessException(SupportalErrorCodes.ValueValidationFailed).WithData("column", column.ColumnName);
                }

                if (column.IsRequired && string.IsNullOrWhiteSpace(raw))
                {
                    throw new BusinessException(SupportalErrorCodes.RequiredValueMissing).WithData("column", column.ColumnName);
                }
            }

            if (column.ValidationRegex != null &&
                !Regex.IsMatch(raw, column.ValidationRegex, RegexOptions.None, TimeSpan.FromMilliseconds(200)))
            {
                throw new BusinessException(SupportalErrorCodes.ValueValidationFailed).WithData("column", column.ColumnName);
            }

            var typed = ColumnValueConverter.FromInvariantString(column.DataKind, raw, column.ColumnName);
            result.Add((column, ColumnValueConverter.ToInvariantString(typed)));
        }

        if (forCreate)
        {
            var missing = table.Columns.FirstOrDefault(c =>
                c.CanSetOnCreate && (c.IsRequired || (c.IsPrimaryKey && !c.IsIdentity)) &&
                result.All(r => r.Item1 != c));
            if (missing != null)
            {
                throw new BusinessException(SupportalErrorCodes.RequiredValueMissing).WithData("column", missing.ColumnName);
            }
        }

        return result;
    }

    private static AuthorizedColumn RequireColumn(AuthorizedTable table, string name) =>
        table.FindColumn(name) ?? throw new BusinessException(SupportalErrorCodes.ColumnNotAuthorized).WithData("column", name);

    private static string DetailsJson(DataCorrectionRequest request, bool old) =>
        JsonSerializer.Serialize(
            request.Details.ToDictionary(
                d => d.ColumnName,
                d => SensitiveValueMasker.MaskIf(d.IsSensitive, old ? d.OldValue : d.NewValue)),
            JsonOptions);

    public static RecordOperation ToRecordOperation(CorrectionOperationType operation) => operation switch
    {
        CorrectionOperationType.Create => RecordOperation.Create,
        CorrectionOperationType.Update => RecordOperation.Update,
        CorrectionOperationType.Delete => RecordOperation.Delete,
        _ => throw new BusinessException(SupportalErrorCodes.CorrectionInvalidState)
    };

    public static ContextCapability ToCapability(RecordOperation operation) => operation switch
    {
        RecordOperation.View => ContextCapability.Browse,
        RecordOperation.Create => ContextCapability.Create,
        RecordOperation.Update => ContextCapability.Update,
        RecordOperation.Delete => ContextCapability.Delete,
        _ => throw new ArgumentOutOfRangeException(nameof(operation))
    };
}
