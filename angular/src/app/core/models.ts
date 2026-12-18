// Hand-written to match the Supportal REST API (the ABP proxy generator needs the ABP CLI).
import {
  ApprovalDecision, ColumnDataKind, CorrectionOperationType, CorrectionStatus, DataAccessType,
  DatabaseAvailabilityStatus, DatabaseContextChangeType, DatabaseContextStatus, DatabaseEnvironment,
  DatabaseObjectType, DatabaseProviderType, FilterOperator, OperationOutcome, QueryDefinitionType,
  QueryExecutionStatus, QueryKind, QueryParameterType, QueryVersionStatus, RiskLevel, TableOperations,
} from './enums';

export interface ListResult<T> { items: T[]; }
export interface PagedResult<T> extends ListResult<T> { totalCount: number; }
export type StringMap = Record<string, string | null>;

// ---------------------------------------------------------------- database contexts

export interface DatabaseContext {
  id: string;
  code: string;
  name: string;
  description?: string;
  applicationName: string;
  environment: DatabaseEnvironment;
  providerType: DatabaseProviderType;
  serverIdentifier: string;
  databaseName: string;
  readSecretReference?: string;
  writeSecretReference?: string;
  connectionTimeoutSeconds: number;
  commandTimeoutSeconds: number;
  maxQueryExecutionSeconds: number;
  maxResultRows: number;
  defaultPageSize: number;
  maxAffectedRecords: number;
  status: DatabaseContextStatus;
  availability: DatabaseAvailabilityStatus;
  lastHealthCheckTime?: string;
  lastHealthCheckMessage?: string;
  isWriteDisabled: boolean;
  configurationVersion: number;
  concurrencyStamp: string;
  creationTime: string;
  lastModificationTime?: string;
}

export interface CreateUpdateDatabaseContext {
  code: string;
  name: string;
  description?: string | null;
  applicationName: string;
  environment: DatabaseEnvironment;
  providerType: DatabaseProviderType;
  serverIdentifier: string;
  databaseName: string;
  readSecretReference?: string | null;
  writeSecretReference?: string | null;
  connectionTimeoutSeconds: number;
  commandTimeoutSeconds: number;
  maxQueryExecutionSeconds: number;
  maxResultRows: number;
  defaultPageSize: number;
  maxAffectedRecords: number;
  concurrencyStamp?: string;
}

export interface GetDatabaseContextsInput {
  filter?: string;
  applicationName?: string;
  environment?: DatabaseEnvironment;
  status?: DatabaseContextStatus;
  skipCount?: number;
  maxResultCount?: number;
  sorting?: string;
}

export interface ConnectionTestResult {
  success: boolean;
  elapsedMilliseconds: number;
  message: string;
  serverVersion?: string;
  availability: DatabaseAvailabilityStatus;
}

export interface DatabaseContextHistory {
  id: string;
  configurationVersion: number;
  changeType: DatabaseContextChangeType;
  changedByUserName?: string;
  snapshotJson: string;
  comment?: string;
  creationTime: string;
}

export interface DatabaseContextPermission {
  id: string;
  databaseContextId: string;
  providerName: string;
  providerKey: string;
  displayName?: string;
  allowedOperations: TableOperations;
  canExecuteQueries: boolean;
  canExportResults: boolean;
  canApprove: boolean;
  canViewSensitiveData: boolean;
}

export interface SetDatabaseContextPermission {
  providerName: string;
  providerKey: string;
  allowedOperations: TableOperations;
  canExecuteQueries: boolean;
  canExportResults: boolean;
  canApprove: boolean;
  canViewSensitiveData: boolean;
}

export interface SelectableDatabaseContext {
  id: string;
  code: string;
  name: string;
  description?: string;
  applicationName: string;
  environment: DatabaseEnvironment;
  providerType: DatabaseProviderType;
  availability: DatabaseAvailabilityStatus;
  isProduction: boolean;
  isWriteDisabled: boolean;
  canBrowse: boolean;
  canCreate: boolean;
  canUpdate: boolean;
  canDelete: boolean;
  canExecuteQueries: boolean;
  canExport: boolean;
  canApprove: boolean;
  canViewSensitive: boolean;
  displayPath: string;
}

export interface DatabaseProviderConfiguration {
  id: string;
  providerType: DatabaseProviderType;
  isEnabled: boolean;
  isSecurityTested: boolean;
  isImplemented: boolean;
  isProductionReady: boolean;
  notes?: string;
}

// ---------------------------------------------------------------- metadata

export interface DiscoveredObject {
  schemaName: string;
  name: string;
  objectType: DatabaseObjectType;
  authorizedTableId?: string;
}

export interface AuthorizedSchema {
  id: string;
  databaseContextId: string;
  schemaName: string;
  description?: string;
  isEnabled: boolean;
}

export interface AuthorizedColumn {
  id: string;
  columnName: string;
  displayName?: string;
  dataType: string;
  dataKind: ColumnDataKind;
  maxLength?: number;
  isNullable: boolean;
  isPrimaryKey: boolean;
  primaryKeyOrder: number;
  isIdentity: boolean;
  isComputed: boolean;
  ordinal: number;
  isVisible: boolean;
  isDisplayColumn: boolean;
  isEditable: boolean;
  isProtected: boolean;
  isSensitive: boolean;
  isSearchable: boolean;
  isFilterable: boolean;
  isSortable: boolean;
  isRequired: boolean;
  isConcurrencyToken: boolean;
  validationRegex?: string;
}

export interface TableOperationPermission {
  providerName: string;
  providerKey: string;
  allowedOperations: TableOperations;
}

export interface AuthorizedTable {
  id: string;
  databaseContextId: string;
  authorizedSchemaId: string;
  schemaName: string;
  tableName: string;
  objectType: DatabaseObjectType;
  displayName: string;
  description?: string;
  isEnabled: boolean;
  allowedOperations: TableOperations;
  riskLevel: RiskLevel;
  maxResultCount: number;
  maxAffectedRecords: number;
  alwaysRequireApproval: boolean;
  defaultSortColumn?: string;
  columns: AuthorizedColumn[];
  operationPermissions: TableOperationPermission[];
  concurrencyStamp: string;
}

export interface UpdateAuthorizedTable {
  displayName: string;
  description?: string | null;
  isEnabled: boolean;
  allowedOperations: TableOperations;
  riskLevel: RiskLevel;
  maxResultCount: number;
  maxAffectedRecords: number;
  alwaysRequireApproval: boolean;
  defaultSortColumn?: string | null;
  primaryKeyColumns?: string[] | null;
  concurrencyStamp?: string;
}

export type UpdateAuthorizedColumn = Pick<AuthorizedColumn,
  'columnName' | 'displayName' | 'isVisible' | 'isDisplayColumn' | 'isEditable' | 'isProtected' | 'isSensitive' |
  'isSearchable' | 'isFilterable' | 'isSortable' | 'isRequired' | 'isConcurrencyToken' | 'validationRegex'>;

// ---------------------------------------------------------------- data explorer

export interface ExplorerTable {
  id: string;
  schemaName: string;
  tableName: string;
  displayName: string;
  description?: string;
  objectType: DatabaseObjectType;
  riskLevel: RiskLevel;
  canCreate: boolean;
  canUpdate: boolean;
  canDelete: boolean;
}

export interface ExplorerSchema { schemaName: string; tables: ExplorerTable[]; }

export interface ExplorerColumn {
  name: string;
  displayName: string;
  dataKind: ColumnDataKind;
  dataType: string;
  maxLength?: number;
  isPrimaryKey: boolean;
  isNullable: boolean;
  isRequired: boolean;
  isDisplayColumn: boolean;
  isSensitive: boolean;
  isMasked: boolean;
  isSearchable: boolean;
  isFilterable: boolean;
  isSortable: boolean;
  canUpdate: boolean;
  canSetOnCreate: boolean;
  validationRegex?: string;
}

export interface ExplorerTableMetadata extends ExplorerTable {
  columns: ExplorerColumn[];
  maxResultCount: number;
  defaultPageSize: number;
}

export interface RecordFilter { column: string; operator: FilterOperator; value?: string | null; }

export interface GetRecordsInput {
  search?: string | null;
  filters: RecordFilter[];
  sortColumn?: string | null;
  sortDescending: boolean;
  skipCount: number;
  maxResultCount: number;
}

export interface RecordPage { columns: string[]; rows: StringMap[]; totalCount: number; elapsedMilliseconds: number; }
export interface RecordDto { key: StringMap; values: StringMap; }

// ---------------------------------------------------------------- queries

export interface QueryParameter {
  name: string;
  displayName?: string;
  description?: string;
  dataType: QueryParameterType;
  isRequired: boolean;
  defaultValue?: string;
  maxLength?: number;
  minValue?: number;
  maxValue?: number;
  validationRegex?: string;
  allowedValues?: string;
  order: number;
}

export interface QueryVersion {
  id: string;
  versionNumber: number;
  definitionType: QueryDefinitionType;
  sqlText?: string;
  storedProcedureName?: string;
  status: QueryVersionStatus;
  changeNote?: string;
  expectedColumns?: string;
  createdByUserName?: string;
  creatorId?: string;
  creationTime: string;
  reviewedByUserName?: string;
  reviewedTime?: string;
  reviewComment?: string;
  parameters: QueryParameter[];
}

export interface PredefinedQuery {
  id: string;
  databaseContextId: string;
  code: string;
  name: string;
  description?: string;
  businessPurpose?: string;
  category?: string;
  kind: QueryKind;
  riskLevel: RiskLevel;
  isActive: boolean;
  timeoutSeconds: number;
  maxResultRows: number;
  allowExport: boolean;
  requiredPermission?: string;
  currentVersionNumber?: number;
  versions: QueryVersion[];
}

export interface CreateQueryVersion {
  definitionType: QueryDefinitionType;
  sqlText?: string | null;
  storedProcedureName?: string | null;
  changeNote?: string | null;
  expectedColumns?: string | null;
  parameters: QueryParameter[];
}

export interface CreatePredefinedQuery {
  code: string;
  name: string;
  kind: QueryKind;
  description?: string | null;
  businessPurpose?: string | null;
  category?: string | null;
  riskLevel: RiskLevel;
  timeoutSeconds: number;
  maxResultRows: number;
  allowExport: boolean;
  requiredPermission?: string | null;
  initialVersion: CreateQueryVersion;
}

export type UpdatePredefinedQuery = Omit<CreatePredefinedQuery, 'code' | 'kind' | 'initialVersion'>;

export interface CatalogQuery {
  id: string;
  code: string;
  name: string;
  description?: string;
  businessPurpose?: string;
  category?: string;
  kind: QueryKind;
  riskLevel: RiskLevel;
  versionNumber: number;
  canExport: boolean;
  expectedColumns?: string;
  parameters: QueryParameter[];
}

export interface ExecuteQueryInput { parameters: StringMap; skipCount: number; maxResultCount: number; }

export interface QueryResult {
  executionId: string;
  versionNumber: number;
  columns: string[];
  rows: (string | null)[][];
  totalCount: number;
  truncated: boolean;
  elapsedMilliseconds: number;
}

export interface QueryExecutionLog {
  id: string;
  databaseContextId: string;
  databaseContextName: string;
  predefinedQueryId: string;
  queryCode: string;
  queryVersionNumber?: number;
  userName?: string;
  parametersJson?: string;
  rowCount: number;
  truncated: boolean;
  durationMilliseconds: number;
  status: QueryExecutionStatus;
  errorMessage?: string;
  isExport: boolean;
  correlationId?: string;
  creationTime: string;
}

export interface PendingQueryVersion {
  queryId: string;
  databaseContextId: string;
  databaseContextName: string;
  queryCode: string;
  queryName: string;
  kind: QueryKind;
  version: QueryVersion;
}

// ---------------------------------------------------------------- corrections

export interface CorrectionDetail { columnName: string; oldValue?: string | null; newValue?: string | null; isSensitive: boolean; }

export interface CorrectionApproval {
  approverId: string;
  approverUserName?: string;
  decision: ApprovalDecision;
  comment?: string;
  decisionTime: string;
}

export interface CorrectionRequest {
  id: string;
  databaseContextId: string;
  databaseContextName: string;
  applicationName: string;
  environment: DatabaseEnvironment;
  isProduction: boolean;
  contextConfigurationVersion: number;
  operation: CorrectionOperationType;
  authorizedTableId?: string;
  schemaName?: string;
  tableName?: string;
  recordKeyJson?: string;
  predefinedQueryId?: string;
  queryVersionNumber?: number;
  queryParametersJson?: string;
  incidentReference: string;
  justification: string;
  riskLevel: RiskLevel;
  requiresApproval: boolean;
  status: CorrectionStatus;
  requesterId: string;
  requesterUserName?: string;
  executedTime?: string;
  affectedRows?: number;
  executionError?: string;
  correlationId?: string;
  creationTime: string;
  details: CorrectionDetail[];
  approvals: CorrectionApproval[];
}

export interface CorrectionPreview {
  request: CorrectionRequest;
  riskLevel: RiskLevel;
  requiresConfirmation: boolean;
  requiresApproval: boolean;
  maxAffectedRecords: number;
  confirmationCode?: string;
}

export interface PrepareRecordChangeInput {
  tableId: string;
  operation: CorrectionOperationType;
  key?: StringMap | null;
  values?: StringMap | null;
  incidentReference: string;
  justification: string;
}

export interface PrepareQueryExecutionInput {
  queryId: string;
  parameters: StringMap;
  incidentReference: string;
  justification: string;
}

export interface ConfirmationInput { confirmed: boolean; confirmationCode?: string | null; }
export interface SubmitCorrectionInput extends ConfirmationInput { executeImmediately: boolean; }

export interface GetCorrectionsInput {
  databaseContextId?: string;
  status?: CorrectionStatus;
  onlyMine?: boolean;
  incidentReference?: string;
  skipCount?: number;
  maxResultCount?: number;
  sorting?: string;
}

// ---------------------------------------------------------------- audit

export interface DataModificationAuditLog {
  id: string;
  creationTime: string;
  userId?: string;
  userName?: string;
  databaseContextId: string;
  databaseContextName: string;
  applicationName: string;
  environment: DatabaseEnvironment;
  providerType: DatabaseProviderType;
  schemaName?: string;
  tableName?: string;
  recordKey?: string;
  operation: CorrectionOperationType;
  predefinedQueryId?: string;
  queryVersionNumber?: number;
  dataCorrectionRequestId?: string;
  incidentReference?: string;
  previousValuesJson?: string;
  newValuesJson?: string;
  approvalInfo?: string;
  outcome: OperationOutcome;
  affectedRows?: number;
  errorDetails?: string;
  correlationId?: string;
}

export interface DatabaseAccessAuditLog {
  id: string;
  creationTime: string;
  userId?: string;
  userName?: string;
  databaseContextId?: string;
  databaseContextName?: string;
  applicationName?: string;
  environment?: DatabaseEnvironment;
  accessType: DataAccessType;
  schemaName?: string;
  tableName?: string;
  recordKey?: string;
  predefinedQueryId?: string;
  queryVersionNumber?: number;
  rowCount?: number;
  outcome: OperationOutcome;
  details?: string;
  correlationId?: string;
}

export interface GetAuditLogsInput {
  userName?: string;
  startTime?: string;
  endTime?: string;
  applicationName?: string;
  databaseContextId?: string;
  environment?: DatabaseEnvironment;
  schemaName?: string;
  tableName?: string;
  recordKey?: string;
  operation?: CorrectionOperationType;
  accessType?: DataAccessType;
  outcome?: OperationOutcome;
  incidentReference?: string;
  skipCount?: number;
  maxResultCount?: number;
  sorting?: string;
}

// ---------------------------------------------------------------- dashboard and safety

export interface Dashboard {
  totalContexts: number;
  availableContexts: number;
  unavailableContexts: number;
  authorizedTables: number;
  predefinedQueries: number;
  pendingApprovals: number;
  failedOperationsLast7Days: number;
  emergencyReadOnly: boolean;
  writesEnabled: boolean;
  recentExecutions: QueryExecutionLog[];
  recentModifications: DataModificationAuditLog[];
  pendingApprovalItems: CorrectionRequest[];
  applications: string[];
}

export interface DashboardFilter { applicationName?: string; databaseContextId?: string; environment?: DatabaseEnvironment; }

export interface SafetySettings {
  emergencyReadOnly: boolean;
  writesEnabled: boolean;
  incidentReferenceRegex: string;
  globalMaxAffectedRecords: number;
}

export interface OperationRiskPolicy {
  id: string;
  databaseContextId?: string | null;
  environment?: DatabaseEnvironment | null;
  operation: CorrectionOperationType;
  minimumRiskLevel: RiskLevel;
  maxAffectedRecords?: number | null;
  isEnabled: boolean;
  description?: string | null;
}

export type CreateUpdateOperationRiskPolicy = Omit<OperationRiskPolicy, 'id'>;
