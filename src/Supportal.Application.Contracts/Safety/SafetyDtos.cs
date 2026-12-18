using System.ComponentModel.DataAnnotations;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Supportal.Safety;

public class SafetySettingsDto
{
    public bool EmergencyReadOnly { get; set; }
    public bool WritesEnabled { get; set; }

    [Required, StringLength(512)]
    public string IncidentReferenceRegex { get; set; } = default!;

    [Range(1, 10_000)]
    public int GlobalMaxAffectedRecords { get; set; }
}

public class OperationRiskPolicyDto : EntityDto<Guid>
{
    public Guid? DatabaseContextId { get; set; }
    public DatabaseEnvironment? Environment { get; set; }
    public CorrectionOperationType Operation { get; set; }
    public RiskLevel MinimumRiskLevel { get; set; }
    public int? MaxAffectedRecords { get; set; }
    public bool IsEnabled { get; set; }
    public string? Description { get; set; }
}

public class CreateUpdateOperationRiskPolicyDto
{
    public Guid? DatabaseContextId { get; set; }
    public DatabaseEnvironment? Environment { get; set; }
    public CorrectionOperationType Operation { get; set; }
    public RiskLevel MinimumRiskLevel { get; set; }

    [Range(1, 10_000)]
    public int? MaxAffectedRecords { get; set; }

    public bool IsEnabled { get; set; } = true;

    [StringLength(1024)]
    public string? Description { get; set; }
}

public interface ISafetyAppService : IApplicationService
{
    Task<SafetySettingsDto> GetAsync();
    Task<SafetySettingsDto> UpdateAsync(SafetySettingsDto input);
}

public interface IRiskPolicyAppService : IApplicationService
{
    Task<ListResultDto<OperationRiskPolicyDto>> GetListAsync();
    Task<OperationRiskPolicyDto> CreateAsync(CreateUpdateOperationRiskPolicyDto input);
    Task<OperationRiskPolicyDto> UpdateAsync(Guid id, CreateUpdateOperationRiskPolicyDto input);
    Task DeleteAsync(Guid id);
}
