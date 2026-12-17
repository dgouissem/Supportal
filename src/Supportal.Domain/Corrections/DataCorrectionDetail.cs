using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace Supportal.Corrections;

/// <summary>One column change of a correction: old value (as read when the request was prepared) and proposed value.</summary>
public class DataCorrectionDetail : Entity<Guid>
{
    public Guid DataCorrectionRequestId { get; private set; }
    public string ColumnName { get; private set; } = default!;

    /// <summary>Invariant string form. Null means database NULL.</summary>
    public string? OldValue { get; private set; }
    public string? NewValue { get; private set; }
    public bool IsSensitive { get; private set; }

    protected DataCorrectionDetail()
    {
    }

    public DataCorrectionDetail(Guid id, Guid requestId, string columnName, string? oldValue, string? newValue, bool isSensitive) : base(id)
    {
        DataCorrectionRequestId = requestId;
        ColumnName = Check.NotNullOrWhiteSpace(columnName, nameof(columnName), 128);
        OldValue = Check.Length(oldValue, nameof(oldValue), CorrectionConsts.MaxValueLength);
        NewValue = Check.Length(newValue, nameof(newValue), CorrectionConsts.MaxValueLength);
        IsSensitive = isSensitive;
    }
}
