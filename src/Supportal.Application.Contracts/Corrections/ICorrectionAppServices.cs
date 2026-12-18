using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Supportal.Corrections;

/// <summary>Data Correction Center. Every write against a target database is a correction request.</summary>
public interface IDataCorrectionAppService : IApplicationService
{
    Task<CorrectionPreviewDto> PrepareRecordChangeAsync(Guid contextId, PrepareRecordChangeInput input);
    Task<CorrectionPreviewDto> PrepareQueryExecutionAsync(Guid contextId, PrepareQueryExecutionInput input);
    Task<DataCorrectionRequestDto> SubmitAsync(Guid id, SubmitCorrectionInput input);
    Task<DataCorrectionRequestDto> ExecuteAsync(Guid id, ExecuteCorrectionInput input);
    Task<DataCorrectionRequestDto> CancelAsync(Guid id);
    Task<DataCorrectionRequestDto> GetAsync(Guid id);
    Task<PagedResultDto<DataCorrectionRequestDto>> GetListAsync(GetCorrectionsInput input);
}

/// <summary>Approval Center for high-risk corrections. Requesters can never approve their own requests.</summary>
public interface IApprovalAppService : IApplicationService
{
    Task<PagedResultDto<DataCorrectionRequestDto>> GetPendingListAsync(GetCorrectionsInput input);
    Task<DataCorrectionRequestDto> ApproveAsync(Guid id, ReviewCorrectionInput input);
    Task<DataCorrectionRequestDto> RejectAsync(Guid id, ReviewCorrectionInput input);
    Task<PagedResultDto<DataCorrectionRequestDto>> GetHistoryAsync(GetCorrectionsInput input);
}
