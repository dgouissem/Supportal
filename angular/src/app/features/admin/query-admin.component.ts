import { ConfigStateService, PermissionDirective, ShortDateTimePipe } from '@abp/ng.core';
import { ModalCloseDirective, ModalComponent, ToasterService } from '@abp/ng.theme.shared';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { QueryDefinitionType, QueryKind, QueryParameterType, QueryVersionStatus, RiskLevel, enumName, enumOptions } from '../../core/enums';
import {
  CreatePredefinedQuery, CreateQueryVersion, DatabaseContext, PendingQueryVersion, PredefinedQuery, QueryParameter, QueryVersion,
} from '../../core/models';
import { ContextStateService } from '../../core/context-state.service';
import { SupportalApiService } from '../../core/supportal-api.service';
import { RiskBadgeComponent, VersionStatusComponent } from '../../shared/ui';

function newVersion(): CreateQueryVersion {
  return { definitionType: QueryDefinitionType.Sql, sqlText: '', storedProcedureName: null, changeNote: null, expectedColumns: null, parameters: [] };
}

function newQuery(): CreatePredefinedQuery {
  return {
    code: '', name: '', kind: QueryKind.ReadOnly, description: null, businessPurpose: null, category: null, riskLevel: RiskLevel.Low,
    timeoutSeconds: 30, maxResultRows: 1000, allowExport: false, requiredPermission: null, initialVersion: newVersion(),
  };
}

/**
 * Predefined query administration. SQL is written here by query managers, checked by the server's SQL guard, and only
 * runs after another person approves the version (always for production and for modification queries).
 */
@Component({
  selector: 'sup-query-admin',
  imports: [FormsModule, ShortDateTimePipe, PermissionDirective, ModalComponent, ModalCloseDirective, RiskBadgeComponent, VersionStatusComponent],
  template: `
    <div class="d-flex flex-wrap align-items-end gap-2 mb-3">
      <h2 class="me-auto mb-0">Predefined queries</h2>
      <select class="form-select w-auto" [ngModel]="contextId()" (ngModelChange)="selectContext($event)" aria-label="Database context">
        <option [ngValue]="null">Choose a database context</option>
        @for (c of contexts(); track c.id) { <option [ngValue]="c.id">{{ c.code }} · {{ c.name }}</option> }
      </select>
      <button *abpPermission="'Supportal.Queries.Manage'" type="button" class="btn btn-primary" [disabled]="!contextId()" (click)="openCreate()">
        <i class="fa fa-plus me-1"></i>New query</button>
    </div>

    <div class="card" *abpPermission="'Supportal.Queries.Approve'">
      <div class="card-header">Versions waiting for review</div>
      <div class="card-body p-0">
        <table class="table table-sm mb-0">
          <tbody>
            @for (p of pending(); track p.version.id) {
              <tr>
                <td>{{ p.databaseContextName }}</td>
                <td><code>{{ p.queryCode }}</code> v{{ p.version.versionNumber }} · {{ p.queryName }}</td>
                <td>{{ kind(p.kind) }}</td>
                <td class="small">by {{ p.version.createdByUserName }}</td>
                <td class="text-end"><button type="button" class="btn btn-sm btn-outline-primary" (click)="review(p)">Review</button></td>
              </tr>
            } @empty { <tr><td class="text-muted p-3">Nothing to review.</td></tr> }
          </tbody>
        </table>
      </div>
    </div>

    @if (contextId()) {
      @for (q of queries(); track q.id) {
        <div class="card">
          <div class="card-header d-flex flex-wrap align-items-center gap-2">
            <strong>{{ q.name }}</strong> <code>{{ q.code }}</code>
            <span class="badge" [class.bg-warning]="q.kind === QueryKind.Modification" [class.text-dark]="q.kind === QueryKind.Modification"
              [class.bg-light]="q.kind === QueryKind.ReadOnly" [class.text-dark]="true">{{ kind(q.kind) }}</span>
            <sup-risk-badge [level]="q.riskLevel" />
            <span class="badge" [class.bg-success]="q.isActive" [class.bg-secondary]="!q.isActive">{{ q.isActive ? 'active' : 'inactive' }}</span>
            <span class="small text-muted">current v{{ q.currentVersionNumber ?? '-' }}</span>
            <div class="ms-auto d-flex gap-1" *abpPermission="'Supportal.Queries.Manage'">
              <button type="button" class="btn btn-sm btn-outline-secondary" (click)="openVersion(q)">New version</button>
              <button type="button" class="btn btn-sm" [class.btn-outline-success]="!q.isActive" [class.btn-outline-warning]="q.isActive"
                (click)="setActive(q, !q.isActive)">{{ q.isActive ? 'Deactivate' : 'Activate' }}</button>
            </div>
          </div>
          <div class="card-body p-0">
            <table class="table table-sm mb-0 align-middle">
              <tbody>
                @for (v of q.versions; track v.id) {
                  <tr>
                    <td class="text-nowrap">v{{ v.versionNumber }}</td>
                    <td><sup-version-status [status]="v.status" /></td>
                    <td class="font-monospace small text-truncate" style="max-width: 32rem" [title]="v.sqlText ?? v.storedProcedureName ?? ''">
                      {{ v.sqlText ?? ('EXEC ' + v.storedProcedureName) }}</td>
                    <td class="small text-muted">{{ v.createdByUserName }} · {{ v.creationTime | shortDateTime }}
                      @if (v.reviewedByUserName) { <br />reviewed by {{ v.reviewedByUserName }} }</td>
                    <td class="text-end text-nowrap">
                      @if (v.status === VersionStatus.Draft || v.status === VersionStatus.Rejected) {
                        <button *abpPermission="'Supportal.Queries.Manage'" type="button" class="btn btn-sm btn-link" (click)="submit(q, v)">Submit</button>
                      }
                      @if (v.status === VersionStatus.PendingApproval) {
                        <button *abpPermission="'Supportal.Queries.Approve'" type="button" class="btn btn-sm btn-link" (click)="reviewVersion(q, v)">Review</button>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      } @empty { <div class="text-muted p-3">No queries for this database yet.</div> }
    }

    <abp-modal [visible]="editorOpen()" (visibleChange)="editorOpen.set($event)" [busy]="busy()" [options]="{ size: 'xl' }">
      <ng-template #abpHeader><h5>{{ editingQuery ? 'New version of ' + editingQuery.code : 'New predefined query' }}</h5></ng-template>
      <ng-template #abpBody>
        <form id="query-form" #f="ngForm" (ngSubmit)="save()">
          @if (!editingQuery) {
            <div class="row g-2 mb-3">
              <div class="col-md-3"><label class="form-label" for="qc">Code *</label><input id="qc" name="qc" class="form-control" required pattern="^[A-Za-z0-9][A-Za-z0-9_.\\-]{1,63}$" [(ngModel)]="query.code" placeholder="customers-by-status" /></div>
              <div class="col-md-5"><label class="form-label" for="qn">Name *</label><input id="qn" name="qn" class="form-control" required [(ngModel)]="query.name" /></div>
              <div class="col-md-2"><label class="form-label" for="qk">Kind</label>
                <select id="qk" name="qk" class="form-select" [(ngModel)]="query.kind">
                  @for (k of kinds; track k.value) { <option [ngValue]="k.value">{{ k.name }}</option> }
                </select></div>
              <div class="col-md-2"><label class="form-label" for="qr">Risk</label>
                <select id="qr" name="qr" class="form-select" [(ngModel)]="query.riskLevel">
                  @for (r of risks; track r.value) { <option [ngValue]="r.value">{{ r.name }}</option> }
                </select></div>
              <div class="col-md-3"><label class="form-label" for="qcat">Category</label><input id="qcat" name="qcat" class="form-control" [(ngModel)]="query.category" /></div>
              <div class="col-md-2"><label class="form-label" for="qt">Timeout (s)</label><input id="qt" name="qt" type="number" min="1" class="form-control" [(ngModel)]="query.timeoutSeconds" /></div>
              <div class="col-md-2"><label class="form-label" for="qm">Max rows</label><input id="qm" name="qm" type="number" min="1" class="form-control" [(ngModel)]="query.maxResultRows" /></div>
              <div class="col-md-2 d-flex align-items-end"><div class="form-check"><input class="form-check-input" type="checkbox" id="qe" name="qe" [(ngModel)]="query.allowExport" /><label class="form-check-label" for="qe">Allow export</label></div></div>
              <div class="col-md-6"><label class="form-label" for="qd">Description</label><input id="qd" name="qd" class="form-control" [(ngModel)]="query.description" /></div>
              <div class="col-md-6"><label class="form-label" for="qp">Business purpose</label><input id="qp" name="qp" class="form-control" [(ngModel)]="query.businessPurpose" /></div>
            </div>
          }

          <div class="row g-2">
            <div class="col-md-3"><label class="form-label" for="vt">Definition</label>
              <select id="vt" name="vt" class="form-select" [(ngModel)]="version.definitionType">
                <option [ngValue]="0">SQL statement</option><option [ngValue]="1">Stored procedure</option>
              </select></div>
            <div class="col-md-9"><label class="form-label" for="vn">Change note</label><input id="vn" name="vn" class="form-control" [(ngModel)]="version.changeNote" /></div>
            @if (version.definitionType === 0) {
              <div class="col-12">
                <label class="form-label" for="sql">SQL *</label>
                <textarea id="sql" name="sql" class="form-control font-monospace" rows="7" required [(ngModel)]="version.sqlText"
                  placeholder="SELECT Id, Name FROM dbo.Customers WHERE Status = @status"></textarea>
                <div class="form-text">One statement. Use <code>&#64;name</code> parameters for every value; string concatenation, comments, batches and DDL are rejected.</div>
              </div>
            } @else {
              <div class="col-md-6"><label class="form-label" for="sp">Procedure *</label><input id="sp" name="sp" class="form-control font-monospace" required [(ngModel)]="version.storedProcedureName" placeholder="dbo.usp_GetCustomer" /></div>
            }
          </div>

          <h6 class="mt-3 d-flex align-items-center">Parameters
            <button type="button" class="btn btn-sm btn-link" (click)="addParameter()"><i class="fa fa-plus"></i> Add</button></h6>
          @for (p of version.parameters; track $index; let i = $index) {
            <div class="row g-1 mb-1 align-items-center">
              <div class="col-md-2"><input class="form-control form-control-sm font-monospace" [name]="'pn' + i" required pattern="^[A-Za-z_][A-Za-z0-9_]{0,63}$" placeholder="name" [(ngModel)]="p.name" /></div>
              <div class="col-md-2"><input class="form-control form-control-sm" [name]="'pd' + i" placeholder="Label" [(ngModel)]="p.displayName" /></div>
              <div class="col-md-2"><select class="form-select form-select-sm" [name]="'pt' + i" [(ngModel)]="p.dataType">
                @for (t of paramTypes; track t.value) { <option [ngValue]="t.value">{{ t.name }}</option> }</select></div>
              <div class="col-md-1"><div class="form-check"><input class="form-check-input" type="checkbox" [id]="'pr' + i" [name]="'pr' + i" [(ngModel)]="p.isRequired" /><label class="form-check-label small" [for]="'pr' + i">req.</label></div></div>
              <div class="col-md-2"><input class="form-control form-control-sm" [name]="'pa' + i" placeholder="Allowed: A|B|C" [(ngModel)]="p.allowedValues" /></div>
              <div class="col-md-2"><input class="form-control form-control-sm font-monospace" [name]="'px' + i" placeholder="Regex" [(ngModel)]="p.validationRegex" /></div>
              <div class="col-md-1"><button type="button" class="btn btn-sm btn-link text-danger" (click)="version.parameters.splice(i, 1)" aria-label="Remove parameter"><i class="fa fa-times"></i></button></div>
            </div>
          }
        </form>
      </ng-template>
      <ng-template #abpFooter>
        <button type="button" class="btn btn-secondary" abpClose>Cancel</button>
        <button type="submit" form="query-form" class="btn btn-primary" [disabled]="busy()">Save as draft</button>
      </ng-template>
    </abp-modal>

    <abp-modal [visible]="reviewOpen()" (visibleChange)="reviewOpen.set($event)" [options]="{ size: 'lg' }">
      <ng-template #abpHeader><h5>Review query version</h5></ng-template>
      <ng-template #abpBody>
        @if (reviewing(); as r) {
          <p><strong>{{ r.queryName }}</strong> <code>{{ r.queryCode }}</code> v{{ r.version.versionNumber }} · {{ r.databaseContextName }} · {{ kind(r.kind) }}</p>
          <pre class="bg-light p-2 small">{{ r.version.sqlText ?? ('EXEC ' + r.version.storedProcedureName) }}</pre>
          @if (r.version.changeNote) { <p class="small">Change note: {{ r.version.changeNote }}</p> }
          <ul class="small">
            @for (p of r.version.parameters; track p.name) {
              <li><code>&#64;{{ p.name }}</code> {{ paramType(p.dataType) }} @if (p.isRequired) { required } @if (p.allowedValues) { · one of {{ p.allowedValues }} } @if (p.validationRegex) { · matches <code>{{ p.validationRegex }}</code> }</li>
            }
          </ul>
          @if (r.version.creatorId === currentUserId) {
            <div class="alert alert-info small">You wrote this version. Someone else has to review it.</div>
          }
          <label class="form-label" for="rc">Comment</label>
          <textarea id="rc" class="form-control" rows="2" [(ngModel)]="reviewComment"></textarea>
        }
      </ng-template>
      <ng-template #abpFooter>
        <button type="button" class="btn btn-outline-danger me-auto" (click)="decide(false)" [disabled]="busy()">Reject</button>
        <button type="button" class="btn btn-secondary" abpClose>Close</button>
        <button type="button" class="btn btn-success" (click)="decide(true)" [disabled]="busy() || reviewing()?.version?.creatorId === currentUserId">Approve</button>
      </ng-template>
    </abp-modal>
  `,
})
export class QueryAdminComponent implements OnInit {
  private api = inject(SupportalApiService);
  private contextState = inject(ContextStateService);
  private toaster = inject(ToasterService);
  protected currentUserId = inject(ConfigStateService).getOne('currentUser')?.id;

  protected contexts = signal<DatabaseContext[]>([]);
  protected contextId = signal<string | null>(null);
  protected queries = signal<PredefinedQuery[]>([]);
  protected pending = signal<PendingQueryVersion[]>([]);
  protected reviewing = signal<PendingQueryVersion | null>(null);
  protected busy = signal(false);
  protected editorOpen = signal(false);
  protected reviewOpen = signal(false);
  protected reviewComment = '';
  protected editingQuery: PredefinedQuery | null = null;
  protected query = newQuery();
  protected version = newVersion();

  protected readonly QueryKind = QueryKind;
  protected readonly VersionStatus = QueryVersionStatus;
  protected kinds = enumOptions(QueryKind);
  protected risks = enumOptions(RiskLevel);
  protected paramTypes = enumOptions(QueryParameterType);

  ngOnInit(): void {
    this.api.getContexts({ maxResultCount: 1000 }).subscribe(r => {
      this.contexts.set(r.items);
      // Start on the database selected in the toolbar, if any.
      const selected = this.contextState.selectedId();
      if (selected && r.items.some(c => c.id === selected)) this.selectContext(selected);
    });
    this.loadPending();
  }

  private loadPending(): void {
    this.api.getPendingQueryVersions().subscribe({ next: r => this.pending.set(r.items), error: () => this.pending.set([]) });
  }

  selectContext(id: string | null): void {
    this.contextId.set(id);
    this.queries.set([]);
    if (id) this.load();
  }

  private load(): void {
    const id = this.contextId();
    if (id) this.api.getManagedQueries(id).subscribe(r => this.queries.set(r.items));
  }

  openCreate(): void {
    this.editingQuery = null;
    this.query = newQuery();
    this.version = this.query.initialVersion;
    this.editorOpen.set(true);
  }

  openVersion(q: PredefinedQuery): void {
    this.editingQuery = q;
    const latest = q.versions[0];
    this.version = latest
      ? { definitionType: latest.definitionType, sqlText: latest.sqlText, storedProcedureName: latest.storedProcedureName, changeNote: null,
          expectedColumns: latest.expectedColumns, parameters: latest.parameters.map(p => ({ ...p })) }
      : newVersion();
    this.editorOpen.set(true);
  }

  addParameter(): void {
    this.version.parameters.push({ name: '', dataType: QueryParameterType.String, isRequired: true, order: this.version.parameters.length } as QueryParameter);
  }

  save(): void {
    const id = this.contextId()!;
    this.version.parameters.forEach((p, i) => (p.order = i));
    const call = this.editingQuery
      ? this.api.addQueryVersion(id, this.editingQuery.id, this.version)
      : this.api.createQuery(id, { ...this.query, initialVersion: this.version });
    this.busy.set(true);
    call.pipe(finalize(() => this.busy.set(false))).subscribe(() => {
      this.toaster.success('Saved as a draft. Submit it for review when ready.');
      this.editorOpen.set(false);
      this.load();
    });
  }

  submit(q: PredefinedQuery, v: QueryVersion): void {
    this.api.queryVersionAction(this.contextId()!, q.id, v.versionNumber, 'submit').subscribe(() => {
      this.toaster.success('Submitted for review.');
      this.load();
      this.loadPending();
    });
  }

  review(p: PendingQueryVersion): void {
    this.reviewComment = '';
    this.reviewing.set(p);
    this.reviewOpen.set(true);
  }

  reviewVersion(q: PredefinedQuery, v: QueryVersion): void {
    const ctx = this.contexts().find(c => c.id === q.databaseContextId);
    this.review({ queryId: q.id, databaseContextId: q.databaseContextId, databaseContextName: ctx?.name ?? '', queryCode: q.code, queryName: q.name, kind: q.kind, version: v });
  }

  decide(approve: boolean): void {
    const r = this.reviewing();
    if (!r) return;
    this.busy.set(true);
    this.api
      .queryVersionAction(r.databaseContextId, r.queryId, r.version.versionNumber, approve ? 'approve' : 'reject', this.reviewComment)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(() => {
        this.toaster.success(approve ? 'Approved. Activate the query to publish it in the catalog.' : 'Rejected.');
        this.reviewOpen.set(false);
        this.load();
        this.loadPending();
      });
  }

  setActive(q: PredefinedQuery, active: boolean): void {
    this.api.setQueryActive(this.contextId()!, q.id, active).subscribe(() => this.load());
  }

  protected kind = (k: QueryKind) => enumName(QueryKind, k);
  protected paramType = (t: QueryParameterType) => enumName(QueryParameterType, t);
}
