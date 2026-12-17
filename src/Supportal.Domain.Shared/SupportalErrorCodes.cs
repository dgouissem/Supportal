namespace Supportal;

public static class SupportalErrorCodes
{
    public const string ContextNotFound = "Supportal:Context:0001";
    public const string ContextNotActive = "Supportal:Context:0002";
    public const string ContextAccessDenied = "Supportal:Context:0003";
    public const string ContextCodeAlreadyExists = "Supportal:Context:0004";
    public const string ContextHasHistoryCannotDelete = "Supportal:Context:0005";
    public const string ContextArchived = "Supportal:Context:0006";
    public const string ContextConfigurationChanged = "Supportal:Context:0007";
    public const string ContextMismatch = "Supportal:Context:0008";

    public const string ProviderNotEnabled = "Supportal:Provider:0001";
    public const string ProviderNotImplemented = "Supportal:Provider:0002";
    public const string ProviderNotAllowedInProduction = "Supportal:Provider:0003";

    public const string SecretReferenceMissing = "Supportal:Secret:0001";
    public const string SecretNotFound = "Supportal:Secret:0002";
    public const string SecretReferenceInvalid = "Supportal:Secret:0003";

    public const string WritesDisabledGlobally = "Supportal:Safety:0001";
    public const string EmergencyReadOnly = "Supportal:Safety:0002";
    public const string WritesDisabledForContext = "Supportal:Safety:0003";
    public const string IncidentReferenceRequired = "Supportal:Safety:0004";
    public const string IncidentReferenceInvalid = "Supportal:Safety:0005";
    public const string ConfirmationRequired = "Supportal:Safety:0006";
    public const string TooManyAffectedRecords = "Supportal:Safety:0007";

    public const string SchemaNotAuthorized = "Supportal:Metadata:0001";
    public const string TableNotAuthorized = "Supportal:Metadata:0002";
    public const string ColumnNotAuthorized = "Supportal:Metadata:0003";
    public const string OperationNotAllowed = "Supportal:Metadata:0004";
    public const string InvalidIdentifier = "Supportal:Metadata:0005";
    public const string PrimaryKeyRequired = "Supportal:Metadata:0006";
    public const string InvalidRecordKey = "Supportal:Metadata:0007";
    public const string ColumnNotEditable = "Supportal:Metadata:0008";
    public const string ValueValidationFailed = "Supportal:Metadata:0009";
    public const string RequiredValueMissing = "Supportal:Metadata:0010";
    public const string TableAlreadyConfigured = "Supportal:Metadata:0011";
    public const string RecordNotFound = "Supportal:Metadata:0012";

    public const string QueryNotFound = "Supportal:Query:0001";
    public const string QueryNotActive = "Supportal:Query:0002";
    public const string QueryContextMismatch = "Supportal:Query:0003";
    public const string QueryParameterInvalid = "Supportal:Query:0004";
    public const string QueryParameterRequired = "Supportal:Query:0005";
    public const string QueryParameterUnknown = "Supportal:Query:0006";
    public const string QuerySqlRejected = "Supportal:Query:0007";
    public const string QueryVersionNotApprovable = "Supportal:Query:0008";
    public const string QueryCannotApproveOwnVersion = "Supportal:Query:0009";
    public const string QueryModificationRequiresCorrection = "Supportal:Query:0010";
    public const string QueryCodeAlreadyExists = "Supportal:Query:0011";
    public const string QueryHasNoApprovedVersion = "Supportal:Query:0012";
    public const string QueryExportNotAllowed = "Supportal:Query:0013";

    public const string CorrectionInvalidState = "Supportal:Correction:0001";
    public const string CorrectionSelfApproval = "Supportal:Correction:0002";
    public const string CorrectionApprovalInvalidated = "Supportal:Correction:0003";
    public const string CorrectionApprovalRequired = "Supportal:Correction:0004";
    public const string CorrectionNoChanges = "Supportal:Correction:0005";
    public const string CorrectionConcurrencyConflict = "Supportal:Correction:0006";
    public const string CorrectionNotOwner = "Supportal:Correction:0007";

    public const string TargetDatabaseError = "Supportal:Target:0001";
    public const string TargetDatabaseTimeout = "Supportal:Target:0002";
    public const string TargetDatabaseUnavailable = "Supportal:Target:0003";
    public const string TargetDatabaseConstraint = "Supportal:Target:0004";
}
