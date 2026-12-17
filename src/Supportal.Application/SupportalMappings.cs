using Supportal.Auditing;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.Queries;

namespace Supportal;

/// <summary>Explicit entity → DTO mapping. Kept manual so no secret or internal field is mapped by accident.</summary>
public static class SupportalMappings
{
    public static DatabaseContextDto ToDto(this DatabaseContext e) => new()
    {
        Id = e.Id,
        Code = e.Code,
        Name = e.Name,
        Description = e.Description,
        ApplicationName = e.ApplicationName,
        Environment = e.Environment,
        ProviderType = e.ProviderType,
        ServerIdentifier = e.ServerIdentifier,
        DatabaseName = e.DatabaseName,
        ReadSecretReference = e.GetSecretReference(SecretPurpose.Read),
        WriteSecretReference = e.GetSecretReference(SecretPurpose.Write),
        ConnectionTimeoutSeconds = e.ConnectionTimeoutSeconds,
        CommandTimeoutSeconds = e.CommandTimeoutSeconds,
        MaxQueryExecutionSeconds = e.MaxQueryExecutionSeconds,
        MaxResultRows = e.MaxResultRows,
        DefaultPageSize = e.DefaultPageSize,
        MaxAffectedRecords = e.MaxAffectedRecords,
        Status = e.Status,
        Availability = e.Availability,
        LastHealthCheckTime = e.LastHealthCheckTime,
        LastHealthCheckMessage = e.LastHealthCheckMessage,
        IsWriteDisabled = e.IsWriteDisabled,
        ConfigurationVersion = e.ConfigurationVersion,
        ConcurrencyStamp = e.ConcurrencyStamp,
        CreationTime = e.CreationTime,
        CreatorId = e.CreatorId,
        LastModificationTime = e.LastModificationTime,
        LastModifierId = e.LastModifierId
    };

    public static DatabaseContextHistoryDto ToDto(this DatabaseContextConfigurationHistory e) => new()
    {
        Id = e.Id,
        ConfigurationVersion = e.ConfigurationVersion,
        ChangeType = e.ChangeType,
        ChangedByUserName = e.ChangedByUserName,
        SnapshotJson = e.SnapshotJson,
        Comment = e.Comment,
        CreationTime = e.CreationTime
    };

    public static DatabaseContextPermissionDto ToDto(this DatabaseContextPermission e) => new()
    {
        Id = e.Id,
        DatabaseContextId = e.DatabaseContextId,
        ProviderName = e.ProviderName,
        ProviderKey = e.ProviderKey,
        AllowedOperations = e.AllowedOperations,
        CanExecuteQueries = e.CanExecuteQueries,
        CanExportResults = e.CanExportResults,
        CanApprove = e.CanApprove,
        CanViewSensitiveData = e.CanViewSensitiveData
    };

    public static AuthorizedSchemaDto ToDto(this AuthorizedSchema e) => new()
    {
        Id = e.Id,
        DatabaseContextId = e.DatabaseContextId,
        SchemaName = e.SchemaName,
        Description = e.Description,
        IsEnabled = e.IsEnabled,
        CreationTime = e.CreationTime,
        CreatorId = e.CreatorId,
        LastModificationTime = e.LastModificationTime,
        LastModifierId = e.LastModifierId
    };

    public static AuthorizedColumnDto ToDto(this AuthorizedColumn c) => new()
    {
        Id = c.Id,
        ColumnName = c.ColumnName,
        DisplayName = c.DisplayName,
        DataType = c.DataType,
        DataKind = c.DataKind,
        MaxLength = c.MaxLength,
        IsNullable = c.IsNullable,
        IsPrimaryKey = c.IsPrimaryKey,
        PrimaryKeyOrder = c.PrimaryKeyOrder,
        IsIdentity = c.IsIdentity,
        IsComputed = c.IsComputed,
        Ordinal = c.Ordinal,
        IsVisible = c.IsVisible,
        IsDisplayColumn = c.IsDisplayColumn,
        IsEditable = c.IsEditable,
        IsProtected = c.IsProtected,
        IsSensitive = c.IsSensitive,
        IsSearchable = c.IsSearchable,
        IsFilterable = c.IsFilterable,
        IsSortable = c.IsSortable,
        IsRequired = c.IsRequired,
        IsConcurrencyToken = c.IsConcurrencyToken,
        ValidationRegex = c.ValidationRegex
    };

    public static AuthorizedTableDto ToDto(this AuthorizedTable e) => new()
    {
        Id = e.Id,
        DatabaseContextId = e.DatabaseContextId,
        AuthorizedSchemaId = e.AuthorizedSchemaId,
        SchemaName = e.SchemaName,
        TableName = e.TableName,
        ObjectType = e.ObjectType,
        DisplayName = e.DisplayName,
        Description = e.Description,
        IsEnabled = e.IsEnabled,
        AllowedOperations = e.AllowedOperations,
        RiskLevel = e.RiskLevel,
        MaxResultCount = e.MaxResultCount,
        MaxAffectedRecords = e.MaxAffectedRecords,
        AlwaysRequireApproval = e.AlwaysRequireApproval,
        DefaultSortColumn = e.DefaultSortColumn,
        Columns = e.Columns.OrderBy(c => c.Ordinal).Select(ToDto).ToList(),
        OperationPermissions = e.OperationPermissions
            .Select(p => new TableOperationPermissionDto { ProviderName = p.ProviderName, ProviderKey = p.ProviderKey, AllowedOperations = p.AllowedOperations })
            .ToList(),
        ConcurrencyStamp = e.ConcurrencyStamp,
        CreationTime = e.CreationTime,
        CreatorId = e.CreatorId,
        LastModificationTime = e.LastModificationTime,
        LastModifierId = e.LastModifierId
    };

    public static QueryParameterDto ToDto(this QueryParameter p) => new()
    {
        Name = p.Name,
        DisplayName = p.DisplayName,
        Description = p.Description,
        DataType = p.DataType,
        IsRequired = p.IsRequired,
        DefaultValue = p.DefaultValue,
        MaxLength = p.MaxLength,
        MinValue = p.MinValue,
        MaxValue = p.MaxValue,
        ValidationRegex = p.ValidationRegex,
        AllowedValues = p.AllowedValues,
        Order = p.Order
    };

    public static QueryVersionDto ToDto(this QueryVersion v) => new()
    {
        Id = v.Id,
        VersionNumber = v.VersionNumber,
        DefinitionType = v.DefinitionType,
        SqlText = v.SqlText,
        StoredProcedureName = v.StoredProcedureName,
        Status = v.Status,
        ChangeNote = v.ChangeNote,
        ExpectedColumns = v.ExpectedColumns,
        CreatedByUserName = v.CreatedByUserName,
        CreatorId = v.CreatorId,
        CreationTime = v.CreationTime,
        ReviewedByUserName = v.ReviewedByUserName,
        ReviewedTime = v.ReviewedTime,
        ReviewComment = v.ReviewComment,
        Parameters = v.Parameters.OrderBy(p => p.Order).Select(ToDto).ToList()
    };

    public static PredefinedQueryDto ToDto(this PredefinedQuery q) => new()
    {
        Id = q.Id,
        DatabaseContextId = q.DatabaseContextId,
        Code = q.Code,
        Name = q.Name,
        Description = q.Description,
        BusinessPurpose = q.BusinessPurpose,
        Category = q.Category,
        Kind = q.Kind,
        RiskLevel = q.RiskLevel,
        IsActive = q.IsActive,
        TimeoutSeconds = q.TimeoutSeconds,
        MaxResultRows = q.MaxResultRows,
        AllowExport = q.AllowExport,
        RequiredPermission = q.RequiredPermission,
        CurrentVersionNumber = q.CurrentVersionNumber,
        Versions = q.Versions.OrderByDescending(v => v.VersionNumber).Select(ToDto).ToList(),
        CreationTime = q.CreationTime,
        CreatorId = q.CreatorId,
        LastModificationTime = q.LastModificationTime,
        LastModifierId = q.LastModifierId
    };

    public static QueryExecutionLogDto ToDto(this QueryExecutionLog e) => new()
    {
        Id = e.Id,
        DatabaseContextId = e.DatabaseContextId,
        DatabaseContextName = e.DatabaseContextName,
        PredefinedQueryId = e.PredefinedQueryId,
        QueryCode = e.QueryCode,
        QueryVersionNumber = e.QueryVersionNumber,
        UserName = e.UserName,
        ParametersJson = e.ParametersJson,
        RowCount = e.RowCount,
        Truncated = e.Truncated,
        DurationMilliseconds = e.DurationMilliseconds,
        Status = e.Status,
        ErrorMessage = e.ErrorMessage,
        IsExport = e.IsExport,
        CorrelationId = e.CorrelationId,
        CreationTime = e.CreationTime
    };

    /// <param name="canViewSensitive">When false, values of sensitive columns are masked.</param>
    public static DataCorrectionRequestDto ToDto(this DataCorrectionRequest r, bool canViewSensitive) => new()
    {
        Id = r.Id,
        DatabaseContextId = r.DatabaseContextId,
        DatabaseContextName = r.DatabaseContextName,
        ApplicationName = r.ApplicationName,
        Environment = r.Environment,
        IsProduction = r.Environment == DatabaseEnvironment.Production,
        ContextConfigurationVersion = r.ContextConfigurationVersion,
        Operation = r.Operation,
        AuthorizedTableId = r.AuthorizedTableId,
        SchemaName = r.SchemaName,
        TableName = r.TableName,
        RecordKeyJson = r.RecordKeyJson,
        PredefinedQueryId = r.PredefinedQueryId,
        QueryVersionNumber = r.QueryVersionNumber,
        QueryParametersJson = r.QueryParametersJson,
        IncidentReference = r.IncidentReference,
        Justification = r.Justification,
        RiskLevel = r.RiskLevel,
        RequiresApproval = r.RequiresApproval,
        Status = r.Status,
        RequesterId = r.RequesterId,
        RequesterUserName = r.RequesterUserName,
        ExecutedTime = r.ExecutedTime,
        AffectedRows = r.AffectedRows,
        ExecutionError = r.ExecutionError,
        CorrelationId = r.CorrelationId,
        Details = r.Details.OrderBy(d => d.ColumnName).Select(d => new DataCorrectionDetailDto
        {
            ColumnName = d.ColumnName,
            IsSensitive = d.IsSensitive,
            OldValue = canViewSensitive ? d.OldValue : SensitiveValueMasker.MaskIf(d.IsSensitive, d.OldValue),
            NewValue = canViewSensitive ? d.NewValue : SensitiveValueMasker.MaskIf(d.IsSensitive, d.NewValue)
        }).ToList(),
        Approvals = r.Approvals.OrderBy(a => a.DecisionTime).Select(a => new DataCorrectionApprovalDto
        {
            ApproverId = a.ApproverId,
            ApproverUserName = a.ApproverUserName,
            Decision = a.Decision,
            Comment = a.Comment,
            DecisionTime = a.DecisionTime
        }).ToList(),
        CreationTime = r.CreationTime,
        CreatorId = r.CreatorId,
        LastModificationTime = r.LastModificationTime,
        LastModifierId = r.LastModifierId
    };

    public static DataModificationAuditLogDto ToDto(this DataModificationAuditLog e) => new()
    {
        Id = e.Id,
        CreationTime = e.CreationTime,
        UserId = e.UserId,
        UserName = e.UserName,
        DatabaseContextId = e.DatabaseContextId,
        DatabaseContextName = e.DatabaseContextName,
        ApplicationName = e.ApplicationName,
        Environment = e.Environment,
        ProviderType = e.ProviderType,
        SchemaName = e.SchemaName,
        TableName = e.TableName,
        RecordKey = e.RecordKey,
        Operation = e.Operation,
        PredefinedQueryId = e.PredefinedQueryId,
        QueryVersionNumber = e.QueryVersionNumber,
        DataCorrectionRequestId = e.DataCorrectionRequestId,
        IncidentReference = e.IncidentReference,
        PreviousValuesJson = e.PreviousValuesJson,
        NewValuesJson = e.NewValuesJson,
        ApprovalInfo = e.ApprovalInfo,
        Outcome = e.Outcome,
        AffectedRows = e.AffectedRows,
        ErrorDetails = e.ErrorDetails,
        CorrelationId = e.CorrelationId
    };

    public static DatabaseAccessAuditLogDto ToDto(this DatabaseAccessAuditLog e) => new()
    {
        Id = e.Id,
        CreationTime = e.CreationTime,
        UserId = e.UserId,
        UserName = e.UserName,
        DatabaseContextId = e.DatabaseContextId,
        DatabaseContextName = e.DatabaseContextName,
        ApplicationName = e.ApplicationName,
        Environment = e.Environment,
        AccessType = e.AccessType,
        SchemaName = e.SchemaName,
        TableName = e.TableName,
        RecordKey = e.RecordKey,
        PredefinedQueryId = e.PredefinedQueryId,
        QueryVersionNumber = e.QueryVersionNumber,
        RowCount = e.RowCount,
        Outcome = e.Outcome,
        Details = e.Details,
        CorrelationId = e.CorrelationId
    };
}
