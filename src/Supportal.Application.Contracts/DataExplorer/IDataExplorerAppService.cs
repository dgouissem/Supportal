using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace Supportal.DataExplorer;

/// <summary>Read access to authorized tables of one context. The context id is validated on every call.</summary>
public interface IDataExplorerAppService : IApplicationService
{
    Task<ListResultDto<ExplorerSchemaDto>> GetNavigationAsync(Guid contextId);
    Task<ExplorerTableMetadataDto> GetTableMetadataAsync(Guid contextId, Guid tableId);
    Task<RecordPageDto> GetRecordsAsync(Guid contextId, Guid tableId, GetRecordsInput input);
    Task<RecordDto> GetRecordAsync(Guid contextId, Guid tableId, GetRecordInput input);
}
