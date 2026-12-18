using System.ComponentModel.DataAnnotations;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Volo.Abp.Application.Dtos;

namespace Supportal.Corrections;

public class DataCorrectionDetailDto
{
    public string ColumnName { get; set; } = default!;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public bool IsSensitive { get; set; }
}

public class DataCorrectionApprovalDto
{
    public Guid ApproverId { get; set; }
    public string? ApproverUserName { get; set; }
    public ApprovalDecision Decision { get; set; }
    public string? Comment { get; set; }
    public DateTime DecisionTime { get; set; }
}

public class DataCorrectionRequestDto : FullAuditedEntityDto<Guid>
{
    public Guid DatabaseContextId { get; set; }
    public string DatabaseContextName { get; set; } = default!;
    public string ApplicationName { get; set; } = default!;
    public DatabaseEnvironment Environment { get; set; }
    public bool IsProduction { get; set; }
    public int ContextConfigurationVersion { get; set; }
    public CorrectionOperationType Operation { get; set; }
    public Guid? AuthorizedTableId { get; set; }
    public string? SchemaName { get; set; }
    public string? TableName { get; set; }
    public string? RecordKeyJson { get; set; }
    public Guid? PredefinedQueryId { get; set; }
    public int? QueryVersionNumber { get; set; }
    public string? QueryParametersJson { get; set; }
    public string IncidentReference { get; set; } = default!;
    public string Justification { get; set; } = default!;
    public RiskLevel RiskLevel { get; set; }
    public bool RequiresApproval { get; set; }
    public CorrectionStatus Status { get; set; }
    public Guid RequesterId { get; set; }
    public string? RequesterUserName { get; set; }
    public DateTime? ExecutedTime { get; set; }
    public int? AffectedRows { get; set; }
    public string? ExecutionError { get; set; }
    public string? CorrelationId { get; set; }
    public List<DataCorrectionDetailDto> Details { get; set; } = new();
    public List<DataCorrectionApprovalDto> Approvals { get; set; } = new();
}

/// <summary>Before/after preview returned after preparation, with the computed risk and required safeguards.</summary>
public class CorrectionPreviewDto
{
    public DataCorrectionRequestDto Request { get; set; } = default!;
    public RiskLevel RiskLevel { get; set; }
    public bool RequiresConfirmation { get; set; }
    public bool RequiresApproval { get; set; }
    public int MaxAffectedRecords { get; set; }
    /// <summary>For production contexts the user must type this code to confirm.</summary>
    public string? ConfirmationCode { get; set; }
}

public class PrepareRecordChangeInput
{
    public Guid TableId { get; set; }
    public CorrectionOperationType Operation { get; set; }
    public Dictionary<string, string?>? Key { get; set; }
    public Dictionary<string, string?>? Values { get; set; }

    [Required, StringLength(CorrectionConsts.MaxIncidentReferenceLength)]
    public string IncidentReference { get; set; } = default!;

    [Required, StringLength(CorrectionConsts.MaxJustificationLength)]
    public string Justification { get; set; } = default!;
}

public class PrepareQueryExecutionInput
{
    public Guid QueryId { get; set; }
    public Dictionary<string, string?> Parameters { get; set; } = new();

    [Required, StringLength(CorrectionConsts.MaxIncidentReferenceLength)]
    public string IncidentReference { get; set; } = default!;

    [Required, StringLength(CorrectionConsts.MaxJustificationLength)]
    public string Justification { get; set; } = default!;
}

public class SubmitCorrectionInput
{
    /// <summary>User ticked the explicit confirmation.</summary>
    public bool Confirmed { get; set; }

    /// <summary>Production contexts: the context code, typed by the user.</summary>
    public string? ConfirmationCode { get; set; }

    /// <summary>When no approval is needed, run immediately after submission.</summary>
    public bool ExecuteImmediately { get; set; } = true;
}

public class ExecuteCorrectionInput
{
    public bool Confirmed { get; set; }
    public string? ConfirmationCode { get; set; }
}

public class ReviewCorrectionInput
{
    [StringLength(CorrectionConsts.MaxCommentLength)]
    public string? Comment { get; set; }
}

public class GetCorrectionsInput : PagedAndSortedResultRequestDto
{
    public Guid? DatabaseContextId { get; set; }
    public CorrectionStatus? Status { get; set; }
    public bool OnlyMine { get; set; }
    public string? IncidentReference { get; set; }
}
