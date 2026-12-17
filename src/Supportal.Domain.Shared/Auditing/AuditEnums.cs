namespace Supportal.Auditing;

public enum DataAccessType
{
    ContextSelected = 0,
    BrowseRecords = 1,
    ViewRecord = 2,
    QueryExecuted = 3,
    QueryExported = 4,
    MetadataDiscovered = 5,
    ConnectionTested = 6,
    AccessDenied = 7
}

public enum OperationOutcome
{
    Succeeded = 0,
    Failed = 1,
    Denied = 2
}
