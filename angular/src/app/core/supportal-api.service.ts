import { Rest, RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AuthorizedSchema, AuthorizedTable, CatalogQuery, ConfirmationInput, ConnectionTestResult, CorrectionPreview,
  CorrectionRequest, CreatePredefinedQuery, CreateQueryVersion, CreateUpdateDatabaseContext,
  CreateUpdateOperationRiskPolicy, Dashboard, DashboardFilter, DatabaseAccessAuditLog, DatabaseContext,
  DatabaseContextHistory, DatabaseContextPermission, DatabaseProviderConfiguration, DataModificationAuditLog,
  DiscoveredObject, ExecuteQueryInput, ExplorerSchema, ExplorerTableMetadata, GetAuditLogsInput,
  GetCorrectionsInput, GetDatabaseContextsInput, GetRecordsInput, ListResult, OperationRiskPolicy, PagedResult,
  PendingQueryVersion, PredefinedQuery, PrepareQueryExecutionInput, PrepareRecordChangeInput, QueryExecutionLog,
  QueryResult, RecordDto, RecordPage, SafetySettings, SelectableDatabaseContext, SetDatabaseContextPermission,
  StringMap, SubmitCorrectionInput, UpdateAuthorizedColumn, UpdateAuthorizedTable, UpdatePredefinedQuery,
} from './models';
import { DatabaseProviderType } from './enums';

const API = 'default';
const BASE = '/api/supportal';

/** Removes undefined, null and empty-string values so they are not sent as query parameters. */
function clean(params: object | undefined): Rest.Params | undefined {
  if (!params) {
    return undefined;
  }
  const result: Record<string, unknown> = {};
  Object.entries(params).forEach(([k, v]) => {
    if (v !== undefined && v !== null && v !== '') {
      result[k] = v;
    }
  });
  return result as Rest.Params;
}

/**
 * Typed client for every Supportal endpoint. The context id is always part of the URL, so a request can
 * never silently run against a different database than the one the user selected.
 */
@Injectable({ providedIn: 'root' })
export class SupportalApiService {
  private rest = inject(RestService);

  private get<T>(url: string, params?: object): Observable<T> {
    return this.rest.request<void, T>({ method: 'GET', url: BASE + url, params: clean(params) }, { apiName: API });
  }

  private send<T>(method: 'POST' | 'PUT' | 'DELETE', url: string, body?: unknown): Observable<T> {
    return this.rest.request<unknown, T>({ method, url: BASE + url, body }, { apiName: API });
  }

  // ------------------------------------------------------------------ context selection

  getAvailableContexts = () => this.get<ListResult<SelectableDatabaseContext>>('/context-selection');
  selectContext = (id: string) => this.send<SelectableDatabaseContext>('POST', `/context-selection/${id}`);

  // ------------------------------------------------------------------ context administration

  getContexts = (input: GetDatabaseContextsInput) => this.get<PagedResult<DatabaseContext>>('/database-contexts', input);
  getContext = (id: string) => this.get<DatabaseContext>(`/database-contexts/${id}`);
  createContext = (input: CreateUpdateDatabaseContext) => this.send<DatabaseContext>('POST', '/database-contexts', input);
  updateContext = (id: string, input: CreateUpdateDatabaseContext) => this.send<DatabaseContext>('PUT', `/database-contexts/${id}`, input);
  deleteContext = (id: string) => this.send<void>('DELETE', `/database-contexts/${id}`);
  changeContextState = (id: string, action: 'activate' | 'deactivate' | 'archive' | 'disable-writes' | 'enable-writes', comment?: string) =>
    this.send<DatabaseContext>('POST', `/database-contexts/${id}/${action}`, { comment });
  testConnection = (id: string) => this.send<ConnectionTestResult>('POST', `/database-contexts/${id}/test-connection`);
  getContextHistory = (id: string) => this.get<ListResult<DatabaseContextHistory>>(`/database-contexts/${id}/history`);
  getContextPermissions = (id: string) => this.get<ListResult<DatabaseContextPermission>>(`/database-contexts/${id}/permissions`);
  setContextPermission = (id: string, input: SetDatabaseContextPermission) =>
    this.send<DatabaseContextPermission>('PUT', `/database-contexts/${id}/permissions`, input);
  deleteContextPermission = (id: string, permissionId: string) => this.send<void>('DELETE', `/database-contexts/${id}/permissions/${permissionId}`);

  getProviders = () => this.get<ListResult<DatabaseProviderConfiguration>>('/database-providers');
  updateProvider = (type: DatabaseProviderType, input: { isEnabled: boolean; isSecurityTested: boolean; notes?: string }) =>
    this.send<DatabaseProviderConfiguration>('PUT', `/database-providers/${type}`, input);

  // ------------------------------------------------------------------ metadata

  discoverSchemas = (contextId: string) => this.get<ListResult<string>>(`/database-contexts/${contextId}/metadata/discover/schemas`);
  discoverObjects = (contextId: string, schemaName?: string) =>
    this.get<ListResult<DiscoveredObject>>(`/database-contexts/${contextId}/metadata/discover/objects`, { schemaName });
  getSchemas = (contextId: string) => this.get<ListResult<AuthorizedSchema>>(`/database-contexts/${contextId}/metadata/schemas`);
  createSchema = (contextId: string, input: { schemaName: string; description?: string }) =>
    this.send<AuthorizedSchema>('POST', `/database-contexts/${contextId}/metadata/schemas`, input);
  updateSchema = (contextId: string, schemaId: string, input: { description?: string; isEnabled: boolean }) =>
    this.send<AuthorizedSchema>('PUT', `/database-contexts/${contextId}/metadata/schemas/${schemaId}`, input);
  getTables = (contextId: string) => this.get<ListResult<AuthorizedTable>>(`/database-contexts/${contextId}/metadata/tables`);
  getTable = (contextId: string, tableId: string) => this.get<AuthorizedTable>(`/database-contexts/${contextId}/metadata/tables/${tableId}`);
  importTable = (contextId: string, schemaName: string, tableName: string) =>
    this.send<AuthorizedTable>('POST', `/database-contexts/${contextId}/metadata/tables/import`, { schemaName, tableName });
  refreshTable = (contextId: string, tableId: string) =>
    this.send<AuthorizedTable>('POST', `/database-contexts/${contextId}/metadata/tables/${tableId}/refresh`);
  updateTable = (contextId: string, tableId: string, input: UpdateAuthorizedTable) =>
    this.send<AuthorizedTable>('PUT', `/database-contexts/${contextId}/metadata/tables/${tableId}`, input);
  updateColumns = (contextId: string, tableId: string, input: UpdateAuthorizedColumn[]) =>
    this.send<AuthorizedTable>('PUT', `/database-contexts/${contextId}/metadata/tables/${tableId}/columns`, input);
  deleteTable = (contextId: string, tableId: string) => this.send<void>('DELETE', `/database-contexts/${contextId}/metadata/tables/${tableId}`);

  // ------------------------------------------------------------------ data explorer

  getNavigation = (contextId: string) => this.get<ListResult<ExplorerSchema>>(`/database-contexts/${contextId}/explorer/navigation`);
  getTableMetadata = (contextId: string, tableId: string) =>
    this.get<ExplorerTableMetadata>(`/database-contexts/${contextId}/explorer/tables/${tableId}`);
  getRecords = (contextId: string, tableId: string, input: GetRecordsInput) =>
    this.send<RecordPage>('POST', `/database-contexts/${contextId}/explorer/tables/${tableId}/records/search`, input);
  getRecord = (contextId: string, tableId: string, key: StringMap) =>
    this.send<RecordDto>('POST', `/database-contexts/${contextId}/explorer/tables/${tableId}/records/get`, { key });

  // ------------------------------------------------------------------ query catalog

  getCatalog = (contextId: string, filter?: string, category?: string) =>
    this.get<ListResult<CatalogQuery>>(`/database-contexts/${contextId}/queries`, { filter, category });
  executeQuery = (contextId: string, queryId: string, input: ExecuteQueryInput) =>
    this.send<QueryResult>('POST', `/database-contexts/${contextId}/queries/${queryId}/execute`, input);
  exportQuery = (contextId: string, queryId: string, input: ExecuteQueryInput) =>
    this.rest.request<ExecuteQueryInput, Blob>(
      { method: 'POST', url: `${BASE}/database-contexts/${contextId}/queries/${queryId}/export`, body: input },
      { apiName: API, responseType: 'blob' as Rest.ResponseType },
    );
  getExecutions = (contextId: string, input: { queryId?: string; onlyMine?: boolean; skipCount?: number; maxResultCount?: number }) =>
    this.get<PagedResult<QueryExecutionLog>>(`/database-contexts/${contextId}/queries/executions`, input);

  // ------------------------------------------------------------------ query management

  getManagedQueries = (contextId: string) => this.get<ListResult<PredefinedQuery>>(`/query-management/contexts/${contextId}`);
  createQuery = (contextId: string, input: CreatePredefinedQuery) =>
    this.send<PredefinedQuery>('POST', `/query-management/contexts/${contextId}`, input);
  updateQuery = (contextId: string, id: string, input: UpdatePredefinedQuery) =>
    this.send<PredefinedQuery>('PUT', `/query-management/contexts/${contextId}/${id}`, input);
  addQueryVersion = (contextId: string, id: string, input: CreateQueryVersion) =>
    this.send<PredefinedQuery>('POST', `/query-management/contexts/${contextId}/${id}/versions`, input);
  queryVersionAction = (contextId: string, id: string, version: number, action: 'submit' | 'approve' | 'reject', comment?: string) =>
    this.send<PredefinedQuery>('POST', `/query-management/contexts/${contextId}/${id}/versions/${version}/${action}`,
      action === 'submit' ? undefined : { comment });
  setQueryActive = (contextId: string, id: string, active: boolean) =>
    this.send<PredefinedQuery>('POST', `/query-management/contexts/${contextId}/${id}/${active ? 'activate' : 'deactivate'}`);
  getPendingQueryVersions = () => this.get<ListResult<PendingQueryVersion>>('/query-management/pending-versions');

  // ------------------------------------------------------------------ corrections and approvals

  prepareRecordChange = (contextId: string, input: PrepareRecordChangeInput) =>
    this.send<CorrectionPreview>('POST', `/corrections/contexts/${contextId}/prepare-record-change`, input);
  prepareQueryExecution = (contextId: string, input: PrepareQueryExecutionInput) =>
    this.send<CorrectionPreview>('POST', `/corrections/contexts/${contextId}/prepare-query-execution`, input);
  submitCorrection = (id: string, input: SubmitCorrectionInput) => this.send<CorrectionRequest>('POST', `/corrections/${id}/submit`, input);
  executeCorrection = (id: string, input: ConfirmationInput) => this.send<CorrectionRequest>('POST', `/corrections/${id}/execute`, input);
  cancelCorrection = (id: string) => this.send<CorrectionRequest>('POST', `/corrections/${id}/cancel`);
  getCorrection = (id: string) => this.get<CorrectionRequest>(`/corrections/${id}`);
  getCorrections = (input: GetCorrectionsInput) => this.get<PagedResult<CorrectionRequest>>('/corrections', input);

  getPendingApprovals = (input: GetCorrectionsInput) => this.get<PagedResult<CorrectionRequest>>('/approvals/pending', input);
  getApprovalHistory = (input: GetCorrectionsInput) => this.get<PagedResult<CorrectionRequest>>('/approvals/history', input);
  approve = (id: string, comment?: string) => this.send<CorrectionRequest>('POST', `/approvals/${id}/approve`, { comment });
  reject = (id: string, comment?: string) => this.send<CorrectionRequest>('POST', `/approvals/${id}/reject`, { comment });

  // ------------------------------------------------------------------ audit, dashboard, safety

  getModificationLogs = (input: GetAuditLogsInput) => this.get<PagedResult<DataModificationAuditLog>>('/audit/modifications', input);
  getAccessLogs = (input: GetAuditLogsInput) => this.get<PagedResult<DatabaseAccessAuditLog>>('/audit/access', input);
  getDashboard = (input: DashboardFilter) => this.get<Dashboard>('/dashboard', input);

  getSafety = () => this.get<SafetySettings>('/safety');
  updateSafety = (input: SafetySettings) => this.send<SafetySettings>('PUT', '/safety', input);
  getRiskPolicies = () => this.get<ListResult<OperationRiskPolicy>>('/risk-policies');
  createRiskPolicy = (input: CreateUpdateOperationRiskPolicy) => this.send<OperationRiskPolicy>('POST', '/risk-policies', input);
  updateRiskPolicy = (id: string, input: CreateUpdateOperationRiskPolicy) => this.send<OperationRiskPolicy>('PUT', `/risk-policies/${id}`, input);
  deleteRiskPolicy = (id: string) => this.send<void>('DELETE', `/risk-policies/${id}`);
}
