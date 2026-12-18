import { ModalCloseDirective, ModalComponent, ToasterService } from '@abp/ng.theme.shared';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ContextStateService } from '../../core/context-state.service';
import { DatabaseContextStatus, DatabaseEnvironment, DatabaseProviderType, enumName, enumOptions } from '../../core/enums';
import { CreateUpdateDatabaseContext, DatabaseContext, GetDatabaseContextsInput } from '../../core/models';
import { SupportalApiService } from '../../core/supportal-api.service';
import { AvailabilityComponent, EnvironmentBadgeComponent, PagerComponent } from '../../shared/ui';

export const SECRET_REFERENCE_PATTERN = '^(kv|env|config):[A-Za-z0-9][A-Za-z0-9_.\\-]{0,126}$';

export function newContextInput(): CreateUpdateDatabaseContext {
  return {
    code: '', name: '', description: null, applicationName: '', environment: DatabaseEnvironment.Development,
    providerType: DatabaseProviderType.SqlServer, serverIdentifier: '', databaseName: '', readSecretReference: null,
    writeSecretReference: null, connectionTimeoutSeconds: 15, commandTimeoutSeconds: 30, maxQueryExecutionSeconds: 60,
    maxResultRows: 1000, defaultPageSize: 25, maxAffectedRecords: 1,
  };
}

/** Administration of database contexts. Connection strings never appear here: only secret references. */
@Component({
  selector: 'sup-contexts',
  imports: [FormsModule, RouterLink, ModalComponent, ModalCloseDirective, EnvironmentBadgeComponent, AvailabilityComponent, PagerComponent],
  template: `
    <div class="d-flex flex-wrap align-items-end gap-2 mb-3">
      <h2 class="me-auto mb-0">Database contexts</h2>
      <input class="form-control form-control-sm w-auto" placeholder="Search" [(ngModel)]="query.filter" (keyup.enter)="load(0)" aria-label="Search" />
      <select class="form-select form-select-sm w-auto" [(ngModel)]="query.environment" (change)="load(0)" aria-label="Environment">
        <option [ngValue]="undefined">Any environment</option>
        @for (e of environments; track e.value) { <option [ngValue]="e.value">{{ e.name }}</option> }
      </select>
      <select class="form-select form-select-sm w-auto" [(ngModel)]="query.status" (change)="load(0)" aria-label="Status">
        <option [ngValue]="undefined">Any status</option>
        @for (s of statuses; track s.value) { <option [ngValue]="s.value">{{ s.name }}</option> }
      </select>
      <button type="button" class="btn btn-sm btn-primary" (click)="openCreate()"><i class="fa fa-plus me-1"></i>New context</button>
    </div>

    <div class="card">
      <div class="card-body p-0">
        <table class="table table-hover mb-0 align-middle">
          <thead><tr><th>Code</th><th>Name</th><th>Application</th><th>Environment</th><th>Provider</th><th>Status</th><th>Health</th><th></th></tr></thead>
          <tbody>
            @for (c of items(); track c.id) {
              <tr>
                <td><a [routerLink]="['/admin/contexts', c.id]"><strong>{{ c.code }}</strong></a></td>
                <td>{{ c.name }}</td>
                <td>{{ c.applicationName }}</td>
                <td><sup-env-badge [environment]="c.environment" /></td>
                <td>{{ provider(c.providerType) }}</td>
                <td>{{ status(c.status) }} @if (c.isWriteDisabled) { <span class="badge bg-warning text-dark">writes off</span> }</td>
                <td><sup-availability [status]="c.availability" /></td>
                <td class="text-end"><a class="btn btn-sm btn-outline-secondary" [routerLink]="['/admin/contexts', c.id]">Manage</a></td>
              </tr>
            } @empty { <tr><td colspan="8" class="text-muted p-3">No database contexts yet.</td></tr> }
          </tbody>
        </table>
      </div>
      <div class="card-footer d-flex justify-content-end">
        <sup-pager [total]="total()" [skip]="query.skipCount ?? 0" [pageSize]="query.maxResultCount ?? 20" [onChange]="pageChange" />
      </div>
    </div>

    <abp-modal [visible]="formOpen()" (visibleChange)="formOpen.set($event)" [busy]="busy()" [options]="{ size: 'lg' }">
      <ng-template #abpHeader><h5>New database context</h5></ng-template>
      <ng-template #abpBody>
        <form id="context-form" #f="ngForm" (ngSubmit)="save()">
          <div class="row g-2">
            <div class="col-md-4">
              <label class="form-label" for="code">Code *</label>
              <input id="code" name="code" class="form-control" required pattern="^[A-Za-z0-9][A-Za-z0-9_.\\-]{1,63}$" [(ngModel)]="form.code" placeholder="BILLING-PROD" />
              <div class="form-text">Permanent. Users type it to confirm production changes.</div>
            </div>
            <div class="col-md-8">
              <label class="form-label" for="name">Name *</label>
              <input id="name" name="name" class="form-control" required maxlength="128" [(ngModel)]="form.name" />
            </div>
            <div class="col-md-4">
              <label class="form-label" for="app">Application *</label>
              <input id="app" name="app" class="form-control" required maxlength="128" [(ngModel)]="form.applicationName" />
            </div>
            <div class="col-md-4">
              <label class="form-label" for="env">Environment *</label>
              <select id="env" name="env" class="form-select" [(ngModel)]="form.environment">
                @for (e of environments; track e.value) { <option [ngValue]="e.value">{{ e.name }}</option> }
              </select>
            </div>
            <div class="col-md-4">
              <label class="form-label" for="provider">Provider *</label>
              <select id="provider" name="provider" class="form-select" [(ngModel)]="form.providerType">
                @for (p of providers; track p.value) { <option [ngValue]="p.value">{{ p.name }}</option> }
              </select>
            </div>
            <div class="col-md-6">
              <label class="form-label" for="server">Server (display only) *</label>
              <input id="server" name="server" class="form-control" required [(ngModel)]="form.serverIdentifier" placeholder="sql-billing-prod-01" />
            </div>
            <div class="col-md-6">
              <label class="form-label" for="db">Database name *</label>
              <input id="db" name="db" class="form-control" required [(ngModel)]="form.databaseName" />
            </div>
            <div class="col-md-6">
              <label class="form-label" for="read">Read secret reference</label>
              <input id="read" name="read" class="form-control font-monospace" [pattern]="secretPattern" [(ngModel)]="form.readSecretReference" placeholder="kv:billing-prod-read" />
            </div>
            <div class="col-md-6">
              <label class="form-label" for="write">Write secret reference</label>
              <input id="write" name="write" class="form-control font-monospace" [pattern]="secretPattern" [(ngModel)]="form.writeSecretReference" placeholder="kv:billing-prod-write" />
            </div>
            <div class="col-12 form-text">
              A reference names a secret in Azure Key Vault (<code>kv:</code>), an environment variable (<code>env:</code>) or, in development only,
              configuration (<code>config:</code>). Never paste a connection string. Leave the write reference empty for a read-only context.
            </div>
            <div class="col-md-12"><label class="form-label" for="desc">Description</label>
              <textarea id="desc" name="desc" class="form-control" rows="2" [(ngModel)]="form.description"></textarea></div>
          </div>
        </form>
      </ng-template>
      <ng-template #abpFooter>
        <button type="button" class="btn btn-secondary" abpClose>Cancel</button>
        <button type="submit" form="context-form" class="btn btn-primary" [disabled]="busy()">Create</button>
      </ng-template>
    </abp-modal>
  `,
})
export class ContextsComponent implements OnInit {
  private api = inject(SupportalApiService);
  private toaster = inject(ToasterService);
  private contextState = inject(ContextStateService);

  protected items = signal<DatabaseContext[]>([]);
  protected total = signal(0);
  protected busy = signal(false);
  protected formOpen = signal(false);
  protected form = newContextInput();
  protected query: GetDatabaseContextsInput = { skipCount: 0, maxResultCount: 20 };
  protected environments = enumOptions(DatabaseEnvironment);
  protected statuses = enumOptions(DatabaseContextStatus);
  protected providers = enumOptions(DatabaseProviderType);
  protected secretPattern = SECRET_REFERENCE_PATTERN;

  ngOnInit(): void {
    this.load(0);
  }

  load(skip: number): void {
    this.query.skipCount = skip;
    this.api.getContexts(this.query).subscribe(r => {
      this.items.set(r.items);
      this.total.set(r.totalCount);
    });
  }

  protected pageChange = (skip: number) => this.load(skip);

  openCreate(): void {
    this.form = newContextInput();
    this.formOpen.set(true);
  }

  save(): void {
    this.busy.set(true);
    this.api
      .createContext({ ...this.form, readSecretReference: this.form.readSecretReference || null, writeSecretReference: this.form.writeSecretReference || null })
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(() => {
        this.toaster.success('Created as a draft. Test the connection, then activate it.');
        this.formOpen.set(false);
        this.load(0);
        this.contextState.refresh();
      });
  }

  protected provider = (p: DatabaseProviderType) => enumName(DatabaseProviderType, p);
  protected status = (s: DatabaseContextStatus) => enumName(DatabaseContextStatus, s);
}
