import { PermissionDirective, ShortDateTimePipe } from '@abp/ng.core';
import { Confirmation, ConfirmationService, ToasterService } from '@abp/ng.theme.shared';
import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { filter, finalize } from 'rxjs';
import { ContextStateService } from '../../core/context-state.service';
import {
  DatabaseContextChangeType, DatabaseContextStatus, DatabaseEnvironment, DatabaseProviderType, TableOperations, enumName, enumOptions,
} from '../../core/enums';
import {
  ConnectionTestResult, CreateUpdateDatabaseContext, DatabaseContext, DatabaseContextHistory, DatabaseContextPermission,
  SetDatabaseContextPermission,
} from '../../core/models';
import { SupportalApiService } from '../../core/supportal-api.service';
import { AvailabilityComponent, EnvironmentBadgeComponent, prettyJson } from '../../shared/ui';
import { SECRET_REFERENCE_PATTERN } from './contexts.component';

type StateAction = 'activate' | 'deactivate' | 'archive' | 'disable-writes' | 'enable-writes';

function emptyGrant(): SetDatabaseContextPermission {
  return {
    providerName: 'U', providerKey: '', allowedOperations: TableOperations.View, canExecuteQueries: false,
    canExportResults: false, canApprove: false, canViewSensitiveData: false,
  };
}

@Component({
  selector: 'sup-context-detail',
  imports: [FormsModule, RouterLink, ShortDateTimePipe, PermissionDirective, EnvironmentBadgeComponent, AvailabilityComponent],
  template: `
    @if (context(); as c) {
      <div class="d-flex flex-wrap align-items-center gap-2 mb-3">
        <a routerLink="/admin/contexts" class="btn btn-sm btn-link px-0"><i class="fa fa-arrow-left"></i></a>
        <h2 class="mb-0 me-2">{{ c.code }}</h2>
        <sup-env-badge [environment]="c.environment" />
        <span class="badge bg-light text-dark">{{ status(c.status) }}</span>
        @if (c.isWriteDisabled) { <span class="badge bg-warning text-dark">Writes disabled</span> }
        <sup-availability [status]="c.availability" />
        <span class="small text-muted">configuration v{{ c.configurationVersion }}</span>
        <div class="ms-auto d-flex flex-wrap gap-1">
          <button *abpPermission="'Supportal.DatabaseContexts.TestConnection'" type="button" class="btn btn-sm btn-outline-primary" (click)="test()" [disabled]="busy()">
            <i class="fa fa-plug me-1"></i>Test connection</button>
          @if (c.status !== Status.Active && c.status !== Status.Archived) {
            <button type="button" class="btn btn-sm btn-success" (click)="act('activate')">Activate</button>
          }
          @if (c.status === Status.Active) {
            <button type="button" class="btn btn-sm btn-outline-secondary" (click)="act('deactivate')">Deactivate</button>
          }
          @if (c.isWriteDisabled) {
            <button type="button" class="btn btn-sm btn-outline-success" (click)="act('enable-writes')">Enable writes</button>
          } @else {
            <button type="button" class="btn btn-sm btn-outline-warning" (click)="act('disable-writes')">Disable writes</button>
          }
          @if (c.status !== Status.Archived) {
            <button type="button" class="btn btn-sm btn-outline-danger" (click)="act('archive')">Archive</button>
          }
          <button type="button" class="btn btn-sm btn-outline-danger" (click)="remove()" title="Only possible when the context has no history">
            <i class="fa fa-trash"></i></button>
        </div>
      </div>

      @if (testResult(); as t) {
        <div class="alert py-2" [class.alert-success]="t.success" [class.alert-danger]="!t.success">
          {{ t.message }} · {{ t.elapsedMilliseconds }} ms @if (t.serverVersion) { · {{ t.serverVersion }} }
        </div>
      }

      <ul class="nav nav-tabs mb-3">
        <li class="nav-item"><button type="button" class="nav-link" [class.active]="tab() === 'settings'" (click)="tab.set('settings')">Settings</button></li>
        <li class="nav-item" *abpPermission="'Supportal.DatabaseContexts.ManagePermissions'">
          <button type="button" class="nav-link" [class.active]="tab() === 'access'" (click)="tab.set('access'); loadGrants()">Access</button></li>
        <li class="nav-item"><button type="button" class="nav-link" [class.active]="tab() === 'history'" (click)="tab.set('history'); loadHistory()">History</button></li>
      </ul>

      @switch (tab()) {
        @case ('settings') {
          <form #f="ngForm" (ngSubmit)="save()" class="card"><div class="card-body">
            <div class="row g-2">
              <div class="col-md-3"><label class="form-label" for="code">Code</label><input id="code" class="form-control" [value]="form.code" disabled /></div>
              <div class="col-md-5"><label class="form-label" for="name">Name *</label><input id="name" name="name" class="form-control" required [(ngModel)]="form.name" /></div>
              <div class="col-md-4"><label class="form-label" for="app">Application *</label><input id="app" name="app" class="form-control" required [(ngModel)]="form.applicationName" /></div>
              <div class="col-md-3"><label class="form-label" for="env">Environment</label>
                <select id="env" name="env" class="form-select" [(ngModel)]="form.environment">
                  @for (e of environments; track e.value) { <option [ngValue]="e.value">{{ e.name }}</option> }
                </select></div>
              <div class="col-md-3"><label class="form-label" for="prov">Provider</label>
                <select id="prov" name="prov" class="form-select" [(ngModel)]="form.providerType">
                  @for (p of providers; track p.value) { <option [ngValue]="p.value">{{ p.name }}</option> }
                </select></div>
              <div class="col-md-3"><label class="form-label" for="srv">Server *</label><input id="srv" name="srv" class="form-control" required [(ngModel)]="form.serverIdentifier" /></div>
              <div class="col-md-3"><label class="form-label" for="db">Database *</label><input id="db" name="db" class="form-control" required [(ngModel)]="form.databaseName" /></div>
              <div class="col-md-6"><label class="form-label" for="rs">Read secret reference</label>
                <input id="rs" name="rs" class="form-control font-monospace" [pattern]="secretPattern" [(ngModel)]="form.readSecretReference" /></div>
              <div class="col-md-6"><label class="form-label" for="ws">Write secret reference</label>
                <input id="ws" name="ws" class="form-control font-monospace" [pattern]="secretPattern" [(ngModel)]="form.writeSecretReference" /></div>
              @for (n of numbers; track n.key) {
                <div class="col-md-2"><label class="form-label small" [for]="n.key">{{ n.label }}</label>
                  <input type="number" class="form-control" [id]="n.key" [name]="n.key" min="1" required [(ngModel)]="$any(form)[n.key]" /></div>
              }
              <div class="col-12"><label class="form-label" for="desc">Description</label>
                <textarea id="desc" name="desc" class="form-control" rows="2" [(ngModel)]="form.description"></textarea></div>
            </div>
            @if (c.lastHealthCheckTime) {
              <div class="small text-muted mt-2">Last health check {{ c.lastHealthCheckTime | shortDateTime }}: {{ c.lastHealthCheckMessage }}</div>
            }
            <div class="alert alert-info small mt-3 mb-0">
              Saving raises the configuration version. Pending or approved changes made under the old version must be approved again.
            </div>
          </div>
          <div class="card-footer text-end"><button type="submit" class="btn btn-primary" [disabled]="f.invalid || busy()">Save</button></div></form>
        }
        @case ('access') {
          <div class="card">
            <div class="card-body p-0">
              <table class="table table-sm mb-0 align-middle">
                <thead><tr><th>Who</th><th>Operations</th><th>Queries</th><th>Export</th><th>Approve</th><th>Sensitive</th><th></th></tr></thead>
                <tbody>
                  @for (g of grants(); track g.id) {
                    <tr>
                      <td>{{ g.providerName === 'R' ? 'Role' : 'User' }}: <strong>{{ g.displayName || g.providerKey }}</strong></td>
                      <td>{{ ops(g.allowedOperations) }}</td>
                      <td>{{ g.canExecuteQueries ? 'yes' : '' }}</td>
                      <td>{{ g.canExportResults ? 'yes' : '' }}</td>
                      <td>{{ g.canApprove ? 'yes' : '' }}</td>
                      <td>{{ g.canViewSensitiveData ? 'yes' : '' }}</td>
                      <td class="text-end">
                        <button type="button" class="btn btn-sm btn-link" (click)="editGrant(g)">Edit</button>
                        <button type="button" class="btn btn-sm btn-link text-danger" (click)="removeGrant(g)">Remove</button>
                      </td>
                    </tr>
                  } @empty { <tr><td colspan="7" class="text-muted p-3">Nobody has access to this database yet.</td></tr> }
                </tbody>
              </table>
            </div>
            <form class="card-footer" #g="ngForm" (ngSubmit)="saveGrant()">
              <div class="row g-2 align-items-end">
                <div class="col-md-2"><label class="form-label small" for="gt">Type</label>
                  <select id="gt" name="gt" class="form-select form-select-sm" [(ngModel)]="grant.providerName">
                    <option value="U">User</option><option value="R">Role</option></select></div>
                <div class="col-md-3"><label class="form-label small" for="gk">{{ grant.providerName === 'R' ? 'Role name' : 'User name or id' }}</label>
                  <input id="gk" name="gk" class="form-control form-control-sm" required [(ngModel)]="grant.providerKey" /></div>
                <div class="col-md-7 d-flex flex-wrap gap-3 small">
                  @for (o of operationFlags; track o.value) {
                    <div class="form-check"><input class="form-check-input" type="checkbox" [id]="'op' + o.value" [name]="'op' + o.value"
                      [ngModel]="hasOp(grant.allowedOperations, o.value)" (ngModelChange)="toggleOp(o.value, $event)" />
                      <label class="form-check-label" [for]="'op' + o.value">{{ o.name }}</label></div>
                  }
                  <div class="form-check"><input class="form-check-input" type="checkbox" id="gq" name="gq" [(ngModel)]="grant.canExecuteQueries" /><label class="form-check-label" for="gq">Queries</label></div>
                  <div class="form-check"><input class="form-check-input" type="checkbox" id="ge" name="ge" [(ngModel)]="grant.canExportResults" /><label class="form-check-label" for="ge">Export</label></div>
                  <div class="form-check"><input class="form-check-input" type="checkbox" id="ga" name="ga" [(ngModel)]="grant.canApprove" /><label class="form-check-label" for="ga">Approve</label></div>
                  <div class="form-check"><input class="form-check-input" type="checkbox" id="gs" name="gs" [(ngModel)]="grant.canViewSensitiveData" /><label class="form-check-label" for="gs">Sensitive data</label></div>
                </div>
                <div class="col-12 text-end"><button type="submit" class="btn btn-sm btn-primary" [disabled]="g.invalid">Save access</button></div>
              </div>
            </form>
          </div>
        }
        @case ('history') {
          <div class="card"><div class="card-body p-0">
            <table class="table table-sm mb-0">
              <thead><tr><th>When</th><th>Version</th><th>Change</th><th>By</th><th>Comment</th><th></th></tr></thead>
              <tbody>
                @for (h of history(); track h.id) {
                  <tr>
                    <td class="small text-muted text-nowrap">{{ h.creationTime | shortDateTime }}</td>
                    <td>v{{ h.configurationVersion }}</td>
                    <td>{{ change(h.changeType) }}</td>
                    <td>{{ h.changedByUserName }}</td>
                    <td class="small">{{ h.comment }}</td>
                    <td><button type="button" class="btn btn-sm btn-link" (click)="snapshot.set(snapshot() === h.id ? null : h.id)">Snapshot</button></td>
                  </tr>
                  @if (snapshot() === h.id) { <tr><td colspan="6"><pre class="small bg-light p-2 mb-0">{{ pretty(h.snapshotJson) }}</pre></td></tr> }
                }
              </tbody>
            </table>
          </div></div>
        }
      }
    }
  `,
})
export class ContextDetailComponent implements OnInit {
  private api = inject(SupportalApiService);
  private toaster = inject(ToasterService);
  private confirmation = inject(ConfirmationService);
  private router = inject(Router);
  private contextState = inject(ContextStateService);

  readonly id = input.required<string>();

  protected context = signal<DatabaseContext | null>(null);
  protected grants = signal<DatabaseContextPermission[]>([]);
  protected history = signal<DatabaseContextHistory[]>([]);
  protected testResult = signal<ConnectionTestResult | null>(null);
  protected tab = signal<'settings' | 'access' | 'history'>('settings');
  protected snapshot = signal<string | null>(null);
  protected busy = signal(false);
  protected form!: CreateUpdateDatabaseContext;
  protected grant = emptyGrant();

  protected readonly Status = DatabaseContextStatus;
  protected environments = enumOptions(DatabaseEnvironment);
  protected providers = enumOptions(DatabaseProviderType);
  protected operationFlags = enumOptions(TableOperations).filter(o => o.value !== 0 && o.value !== TableOperations.All);
  protected secretPattern = SECRET_REFERENCE_PATTERN;
  protected numbers = [
    { key: 'connectionTimeoutSeconds', label: 'Connect timeout (s)' },
    { key: 'commandTimeoutSeconds', label: 'Command timeout (s)' },
    { key: 'maxQueryExecutionSeconds', label: 'Max query time (s)' },
    { key: 'maxResultRows', label: 'Max result rows' },
    { key: 'defaultPageSize', label: 'Page size' },
    { key: 'maxAffectedRecords', label: 'Max affected rows' },
  ];

  ngOnInit(): void {
    this.load();
  }

  private load(): void {
    this.api.getContext(this.id()).subscribe(c => {
      this.context.set(c);
      this.form = {
        code: c.code, name: c.name, description: c.description, applicationName: c.applicationName, environment: c.environment,
        providerType: c.providerType, serverIdentifier: c.serverIdentifier, databaseName: c.databaseName,
        readSecretReference: c.readSecretReference, writeSecretReference: c.writeSecretReference,
        connectionTimeoutSeconds: c.connectionTimeoutSeconds, commandTimeoutSeconds: c.commandTimeoutSeconds,
        maxQueryExecutionSeconds: c.maxQueryExecutionSeconds, maxResultRows: c.maxResultRows, defaultPageSize: c.defaultPageSize,
        maxAffectedRecords: c.maxAffectedRecords, concurrencyStamp: c.concurrencyStamp,
      };
    });
  }

  save(): void {
    this.busy.set(true);
    this.api
      .updateContext(this.id(), { ...this.form, readSecretReference: this.form.readSecretReference || null, writeSecretReference: this.form.writeSecretReference || null })
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(() => {
        this.toaster.success('Saved.');
        this.load();
        this.contextState.refresh();
      });
  }

  test(): void {
    this.busy.set(true);
    this.api.testConnection(this.id()).pipe(finalize(() => this.busy.set(false))).subscribe(r => {
      this.testResult.set(r);
      this.load();
    });
  }

  act(action: StateAction): void {
    const c = this.context();
    if (!c) return;
    const severe = action === 'archive' || action === 'disable-writes' || (c.environment === DatabaseEnvironment.Production && action !== 'enable-writes');
    const run = () =>
      this.api.changeContextState(this.id(), action).subscribe(() => {
        this.toaster.success('Done.');
        this.load();
        this.contextState.refresh();
      });
    if (!severe) {
      run();
      return;
    }
    this.confirmation
      .warn(`${action.replace('-', ' ')} ${c.code}?`, 'Please confirm')
      .pipe(filter(s => s === Confirmation.Status.confirm))
      .subscribe(run);
  }

  remove(): void {
    const c = this.context();
    if (!c) return;
    this.confirmation
      .warn(`Delete ${c.code}? This only works when nothing has ever been run against it. Archive it otherwise.`, 'Delete context')
      .pipe(filter(s => s === Confirmation.Status.confirm))
      .subscribe(() =>
        this.api.deleteContext(this.id()).subscribe(() => {
          this.contextState.refresh();
          this.router.navigateByUrl('/admin/contexts');
        }),
      );
  }

  loadGrants(): void {
    this.api.getContextPermissions(this.id()).subscribe(r => this.grants.set(r.items));
  }

  loadHistory(): void {
    this.api.getContextHistory(this.id()).subscribe(r => this.history.set(r.items));
  }

  protected hasOp = (ops: number, flag: number) => (ops & flag) !== 0;

  toggleOp(flag: number, on: boolean): void {
    this.grant.allowedOperations = on ? this.grant.allowedOperations | flag : this.grant.allowedOperations & ~flag;
  }

  editGrant(g: DatabaseContextPermission): void {
    const { providerName, providerKey, allowedOperations, canExecuteQueries, canExportResults, canApprove, canViewSensitiveData } = g;
    this.grant = { providerName, providerKey, allowedOperations, canExecuteQueries, canExportResults, canApprove, canViewSensitiveData };
  }

  saveGrant(): void {
    this.api.setContextPermission(this.id(), this.grant).subscribe(() => {
      this.grant = emptyGrant();
      this.loadGrants();
    });
  }

  removeGrant(g: DatabaseContextPermission): void {
    this.confirmation
      .warn(`Remove access for ${g.displayName || g.providerKey}?`, 'Remove access')
      .pipe(filter(s => s === Confirmation.Status.confirm))
      .subscribe(() => this.api.deleteContextPermission(this.id(), g.id).subscribe(() => this.loadGrants()));
  }

  protected status = (s: DatabaseContextStatus) => enumName(DatabaseContextStatus, s);
  protected change = (c: DatabaseContextChangeType) => enumName(DatabaseContextChangeType, c);
  protected ops = (o: TableOperations) =>
    o === TableOperations.All ? 'All' : this.operationFlags.filter(f => (o & f.value) !== 0).map(f => f.name).join(', ') || 'None';
  protected pretty = prettyJson;
}
