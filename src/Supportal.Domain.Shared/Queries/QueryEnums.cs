namespace Supportal.Queries;

public enum QueryKind
{
    ReadOnly = 0,

    /// <summary>Modifies data. Can only be run through the Data Correction workflow.</summary>
    Modification = 1
}

public enum QueryDefinitionType
{
    Sql = 0,
    StoredProcedure = 1
}

public enum QueryParameterType
{
    String = 0,
    Int32 = 1,
    Int64 = 2,
    Decimal = 3,
    Boolean = 4,
    DateTime = 5,
    Date = 6,
    Guid = 7
}

public enum QueryVersionStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Rejected = 3,
    Superseded = 4
}

public enum QueryExecutionStatus
{
    Succeeded = 0,
    Failed = 1,
    Denied = 2,
    Cancelled = 3
}
