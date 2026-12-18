namespace Supportal.Metadata;

public enum DatabaseObjectType
{
    Table = 0,
    View = 1
}

[Flags]
public enum TableOperations
{
    None = 0,
    View = 1,
    Create = 2,
    Update = 4,
    Delete = 8,
    All = View | Create | Update | Delete
}

public enum RecordOperation
{
    View = 0,
    Create = 1,
    Update = 2,
    Delete = 3
}

public enum RiskLevel
{
    Low = 0,
    Medium = 1,
    High = 2
}

public enum ColumnDataKind
{
    String = 0,
    Int16 = 1,
    Int32 = 2,
    Int64 = 3,
    Decimal = 4,
    Double = 5,
    Boolean = 6,
    DateTime = 7,
    DateTimeOffset = 8,
    Date = 9,
    Time = 10,
    Guid = 11,
    Binary = 12,
    Other = 99
}

public enum FilterOperator
{
    Equals = 0,
    NotEquals = 1,
    Contains = 2,
    StartsWith = 3,
    GreaterThan = 4,
    GreaterThanOrEqual = 5,
    LessThan = 6,
    LessThanOrEqual = 7,
    IsNull = 8,
    IsNotNull = 9
}

public static class RecordOperationExtensions
{
    public static TableOperations ToFlag(this RecordOperation operation) => operation switch
    {
        RecordOperation.View => TableOperations.View,
        RecordOperation.Create => TableOperations.Create,
        RecordOperation.Update => TableOperations.Update,
        RecordOperation.Delete => TableOperations.Delete,
        _ => TableOperations.None
    };
}
