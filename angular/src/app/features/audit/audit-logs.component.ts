import { ShortDateTimePipe } from '@abp/ng.core';
import { ModalCloseDirective, ModalComponent } from '@abp/ng.theme.shared';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  CorrectionOperationType, DataAccessType, DatabaseEnvironment, OperationOutcome, enumName, enumOptions,
} from '../../core/enums';
import { DataModificationAuditLog, DatabaseAccessAuditLog, GetAuditLogsInput } from '../../core/models';
import { SupportalApiService } from '../../core/supportal-api.service';
import { EnvironmentBadgeComponent, OutcomeComponent, PagerComponent, prettyJson } from '../../shared/ui';

/** Audit viewer for data changes and data access, across all databases. Sensitive values are stored masked. */
@Component({
  selector: 'sup-audit-logs',
  imports: [FormsModule, ShortDateTimePipe, ModalComponent, ModalCloseDirective, EnvironmentBadgeComponent, OutcomeComponent, PagerComponent],
  template: `
    <h2>Audit logs</h2>
    <ul class="nav nav-tabs mb-3">
      <li class="nav-item"><button type="button" class="nav-link" [class.active]="tab() === 'changes'" (click)="switchTab('changes')">Data changes</button></li>
      <li class="nav-item"><button type="button" class="nav-link" [class.active]="tab() === 'access'" (click)="switchTab('access')">Data access</button></li>
    </ul>

    <form class="row g-2 mb-3" (ngSubmit)="load(0)">
      <div class="col-md-2"><input class="form-control form-control-sm" name="user" placeholder="User" [(ngModel)]="filter.userName" aria-label="User" /></div>
      <div class="col-md-2"><input class="form-control form-control-sm" name="app" placeholder="Application" [(ngModel)]="filter.applicationName" aria-label="Application" /></div>
      <div class="col-md-2">
        <select class="form-select form-select-sm" name="env" [(ngModel)]="filter.environment" aria-label="Environment">
          <option [ngValue]="undefined">Any environment</option>
          @for (e of environments; track e.value) { <option [ngValue]="e.value">{{ e.name }}</option> }
        </select>
      </div>
      <div class="col-md-2"><input class="form-control form-control-sm" name="table" placeholder="Table" [(ngModel)]="filter.tableName" aria-label="Table" /></div>
      <div class="col-md-2"><input class="form-control form-control-sm" name="key" placeholder="Record key" [(ngModel)]="filter.recordKey" aria-label="Record key" /></div>
      @if (tab() === 'changes') {
        <div class="col-md-2"><input class="form-control form-control-sm" name="incident" placeholder="Incident" [(ngModel)]="filter.incidentReference" aria-label="Incident" /></div>
        <div class="col-md-2">
          <select class="form-select form-select-sm" name="op" [(ngModel)]="filter.operation" aria-label="Operation">
            <option [ngValue]="undefined">Any operation</option>
            @for (o of operations; track o.value) { <option [ngValue]="o.value">{{ o.name }}</option> }
          </select>
        </div>
      } @else {
        <div class="col-md-2">
          <select class="form-select form-select-sm" name="access" [(ngModel)]="filter.accessType" aria-label="Access type">
            <option [ngValue]="undefined">Any access</option>
            @for (o of accessTypes; track o.value) { <option [ngValue]="o.value">{{ o.name }}</option> }
          </select>
        </div>
      }
      <div class="col-md-2">
        <select class="form-select form-select-sm" name="outcome" [(ngModel)]="filter.outcome" aria-label="Outcome">
          <option [ngValue]="undefined">Any outcome</option>
          @for (o of outcomes; track o.value) { <option [ngValue]="o.value">{{ o.name }}</option> }
        </select>
      </div>
      <div class="col-md-2"><input class="form-control form-control-sm" type="date" name="from" [(ngModel)]="from" aria-label="From" /></div>
      <div class="col-md-2"><input class="form-control form-control-sm" type="date" name="to" [(ngModel)]="to" aria-label="To" /></div>
      <div class="col-auto"><button class="btn btn-sm btn-primary" type="submit">Filter</button></div>
    </form>

    <div class="card">
      <div class="card-body p-0">
        @if (tab() === 'changes') {
          <table class="table table-sm table-hover mb-0">
            <thead><tr><th>When</th><th>User</th><th>Database</th><th>Operation</th><th>Object</th><th>Key</th><th>Incident</th><th>Rows</th><th>Outcome</th></tr></thead>
            <tbody>
              @for (m of changes(); track m.id) {
                <tr role="button" (click)="selectedChange.set(m); detailOpen.set(true)">
                  <td class="small text-muted text-nowrap">{{ m.creationTime | shortDateTime }}</td>
                  <td>{{ m.userName }}</td>
                  <td>{{ m.databaseContextName }} <sup-env-badge [environment]="m.environment" /></td>
                  <td>{{ op(m.operation) }}</td>
                  <td><code>{{ m.tableName ?? ('query v' + m.queryVersionNumber) }}</code></td>
                  <td class="small font-monospace">{{ m.recordKey }}</td>
                  <td>{{ m.incidentReference }}</td>
                  <td>{{ m.affectedRows }}</td>
                  <td><sup-outcome [outcome]="m.outcome" /></td>
                </tr>
              } @empty { <tr><td colspan="9" class="text-muted p-3">No entries.</td></tr> }
            </tbody>
          </table>
        } @else {
          <table class="table table-sm mb-0">
            <thead><tr><th>When</th><th>User</th><th>Database</th><th>Access</th><th>Object</th><th>Key</th><th>Rows</th><th>Outcome</th><th>Details</th></tr></thead>
            <tbody>
              @for (a of access(); track a.id) {
                <tr>
                  <td class="small text-muted text-nowrap">{{ a.creationTime | shortDateTime }}</td>
                  <td>{{ a.userName }}</td>
                  <td>{{ a.databaseContextName }}</td>
                  <td>{{ accessName(a.accessType) }}</td>
                  <td><code>{{ a.tableName }}</code></td>
                  <td class="small font-monospace">{{ a.recordKey }}</td>
                  <td>{{ a.rowCount }}</td>
                  <td><sup-outcome [outcome]="a.outcome" /></td>
                  <td class="small text-truncate" style="max-width: 18rem">{{ a.details }}</td>
                </tr>
              } @empty { <tr><td colspan="9" class="text-muted p-3">No entries.</td></tr> }
            </tbody>
          </table>
        }
      </div>
      <div class="card-footer d-flex justify-content-end">
        <sup-pager [total]="total()" [skip]="filter.skipCount ?? 0" [pageSize]="filter.maxResultCount ?? 25" [onChange]="pageChange" />
      </div>
    </div>

    <abp-modal [visible]="detailOpen()" (visibleChange)="detailOpen.set($event)" [options]="{ size: 'lg' }">
      <ng-template #abpHeader><h5>Change details</h5></ng-template>
      <ng-template #abpBody>
        @if (selectedChange(); as m) {
          <dl class="row small mb-2">
            <dt class="col-3">Correlation id</dt><dd class="col-9 font-monospace">{{ m.correlationId }}</dd>
            <dt class="col-3">Request</dt><dd class="col-9 font-monospace">{{ m.dataCorrectionRequestId }}</dd>
            <dt class="col-3">Approval</dt><dd class="col-9">{{ m.approvalInfo || 'Not required' }}</dd>
            @if (m.errorDetails) { <dt class="col-3">Error</dt><dd class="col-9 text-danger">{{ m.errorDetails }}</dd> }
          </dl>
          <div class="row g-2">
            <div class="col-md-6"><div class="small text-muted">Before</div><pre class="bg-light p-2 small">{{ pretty(m.previousValuesJson) }}</pre></div>
            <div class="col-md-6"><div class="small text-muted">After</div><pre class="bg-light p-2 small">{{ pretty(m.newValuesJson) }}</pre></div>
          </div>
        }
      </ng-template>
      <ng-template #abpFooter><button type="button" class="btn btn-secondary" abpClose>Close</button></ng-template>
    </abp-modal>
  `,
})
export class AuditLogsComponent implements OnInit {
  private api = inject(SupportalApiService);

  protected tab = signal<'changes' | 'access'>('changes');
  protected changes = signal<DataModificationAuditLog[]>([]);
  protected access = signal<DatabaseAccessAuditLog[]>([]);
  protected total = signal(0);
  protected selectedChange = signal<DataModificationAuditLog | null>(null);
  protected detailOpen = signal(false);
  protected filter: GetAuditLogsInput = { skipCount: 0, maxResultCount: 25 };
  protected from = '';
  protected to = '';
  protected environments = enumOptions(DatabaseEnvironment);
  protected operations = enumOptions(CorrectionOperationType);
  protected accessTypes = enumOptions(DataAccessType);
  protected outcomes = enumOptions(OperationOutcome);

  ngOnInit(): void {
    this.load(0);
  }

  switchTab(tab: 'changes' | 'access'): void {
    this.tab.set(tab);
    this.load(0);
  }

  load(skip: number): void {
    this.filter.skipCount = skip;
    const input: GetAuditLogsInput = {
      ...this.filter,
      startTime: this.from ? new Date(this.from).toISOString() : undefined,
      endTime: this.to ? new Date(new Date(this.to).getTime() + 86_400_000).toISOString() : undefined,
    };
    if (this.tab() === 'changes') {
      this.api.getModificationLogs({ ...input, accessType: undefined }).subscribe(r => {
        this.changes.set(r.items);
        this.total.set(r.totalCount);
      });
    } else {
      this.api.getAccessLogs({ ...input, operation: undefined, incidentReference: undefined }).subscribe(r => {
        this.access.set(r.items);
        this.total.set(r.totalCount);
      });
    }
  }

  protected pageChange = (skip: number) => this.load(skip);
  protected op = (o: CorrectionOperationType) => enumName(CorrectionOperationType, o);
  protected accessName = (a: DataAccessType) => enumName(DataAccessType, a);
  protected pretty = prettyJson;
}
