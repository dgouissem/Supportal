// Mirrors Supportal.Domain.Shared enums. ABP serializes enums as numbers.

export enum DatabaseEnvironment { Development = 0, Testing = 1, Staging = 2, Production = 3, Other = 9 }
export enum DatabaseProviderType { SqlServer = 1, PostgreSql = 2, MySql = 3, Oracle = 4, Sqlite = 99 }
export enum DatabaseContextStatus { Draft = 0, Active = 1, Inactive = 2, Archived = 3 }
export enum DatabaseAvailabilityStatus { Unknown = 0, Available = 1, Degraded = 2, Unavailable = 3 }
export enum DatabaseContextChangeType {
  Created = 0, Updated = 1, Activated = 2, Deactivated = 3, Archived = 4, WritesDisabled = 5,
  WritesEnabled = 6, SecretReferenceChanged = 7, PermissionChanged = 8, ConnectionTested = 9,
}
export enum DatabaseObjectType { Table = 0, View = 1 }
export enum TableOperations { None = 0, View = 1, Create = 2, Update = 4, Delete = 8, All = 15 }
export enum RiskLevel { Low = 0, Medium = 1, High = 2 }
export enum ColumnDataKind {
  String = 0, Int16 = 1, Int32 = 2, Int64 = 3, Decimal = 4, Double = 5, Boolean = 6, DateTime = 7,
  DateTimeOffset = 8, Date = 9, Time = 10, Guid = 11, Binary = 12, Other = 99,
}
export enum FilterOperator {
  Equals = 0, NotEquals = 1, Contains = 2, StartsWith = 3, GreaterThan = 4, GreaterThanOrEqual = 5,
  LessThan = 6, LessThanOrEqual = 7, IsNull = 8, IsNotNull = 9,
}
export enum QueryKind { ReadOnly = 0, Modification = 1 }
export enum QueryDefinitionType { Sql = 0, StoredProcedure = 1 }
export enum QueryParameterType { String = 0, Int32 = 1, Int64 = 2, Decimal = 3, Boolean = 4, DateTime = 5, Date = 6, Guid = 7 }
export enum QueryVersionStatus { Draft = 0, PendingApproval = 1, Approved = 2, Rejected = 3, Superseded = 4 }
export enum QueryExecutionStatus { Succeeded = 0, Failed = 1, Denied = 2, Cancelled = 3 }
export enum CorrectionOperationType { Create = 0, Update = 1, Delete = 2, ExecuteQuery = 3 }
export enum CorrectionStatus {
  Draft = 0, PendingApproval = 1, Approved = 2, Rejected = 3, Executing = 4, Executed = 5, Failed = 6, Cancelled = 7,
}
export enum ApprovalDecision { Approved = 0, Rejected = 1, Invalidated = 2 }
export enum DataAccessType {
  ContextSelected = 0, BrowseRecords = 1, ViewRecord = 2, QueryExecuted = 3, QueryExported = 4,
  MetadataDiscovered = 5, ConnectionTested = 6, AccessDenied = 7,
}
export enum OperationOutcome { Succeeded = 0, Failed = 1, Denied = 2 }

/** Turns a numeric enum into [{ value, name }] for selects. */
export function enumOptions<T extends Record<string, string | number>>(e: T): { value: number; name: string }[] {
  return Object.keys(e)
    .filter(k => isNaN(Number(k)))
    .map(k => ({ value: e[k] as number, name: splitWords(k) }));
}

export function enumName<T extends Record<string, string | number>>(e: T, value: number | null | undefined): string {
  if (value === null || value === undefined) {
    return '';
  }
  const key = (e as Record<string | number, string | number>)[value];
  return typeof key === 'string' ? splitWords(key) : String(value);
}

function splitWords(s: string): string {
  return s.replace(/([a-z0-9])([A-Z])/g, '$1 $2');
}

export const Permissions = {
  Dashboard: 'Supportal.Dashboard',
  Contexts: 'Supportal.DatabaseContexts',
  ContextsManage: 'Supportal.DatabaseContexts.Manage',
  ContextsSelect: 'Supportal.DatabaseContexts.Select',
  ContextsTestConnection: 'Supportal.DatabaseContexts.TestConnection',
  ContextsManagePermissions: 'Supportal.DatabaseContexts.ManagePermissions',
  DataExplorer: 'Supportal.DataExplorer',
  Metadata: 'Supportal.Metadata',
  MetadataDiscover: 'Supportal.Metadata.Discover',
  MetadataManage: 'Supportal.Metadata.Manage',
  Queries: 'Supportal.Queries',
  QueriesExecute: 'Supportal.Queries.Execute',
  QueriesExport: 'Supportal.Queries.Export',
  QueriesManage: 'Supportal.Queries.Manage',
  QueriesApprove: 'Supportal.Queries.Approve',
  Records: 'Supportal.Records',
  RecordsView: 'Supportal.Records.View',
  RecordsCreate: 'Supportal.Records.Create',
  RecordsUpdate: 'Supportal.Records.Update',
  RecordsDelete: 'Supportal.Records.Delete',
  Corrections: 'Supportal.DataCorrection',
  CorrectionsApprove: 'Supportal.DataCorrection.Approve',
  AuditLogs: 'Supportal.AuditLogs',
  Configuration: 'Supportal.Configuration',
  Safety: 'Supportal.Configuration.Safety',
  RiskPolicies: 'Supportal.Configuration.RiskPolicies',
  Providers: 'Supportal.Configuration.Providers',
} as const;
