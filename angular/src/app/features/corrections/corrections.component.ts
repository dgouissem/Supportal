import { ConfigStateService, ShortDateTimePipe } from '@abp/ng.core';
import { ModalCloseDirective, ModalComponent, ToasterService } from '@abp/ng.theme.shared';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { ApprovalDecision, CorrectionOperationType, CorrectionStatus, enumName, enumOptions } from '../../core/enums';
import { CorrectionRequest, GetCorrectionsInput } from '../../core/models';
import { SupportalApiService } from '../../core/supportal-api.service';
import { CorrectionDetailsComponent } from '../../shared/correction-details.component';
import { CorrectionStatusComponent, EnvironmentBadgeComponent, PagerComponent, RiskBadgeComponent } from '../../shared/ui';

/** Data correction center: the user's own requests, their status, and running approved ones. */
@Component({
  selector: 'sup-corrections',
  imports: [FormsModule, ShortDateTimePipe, ModalComponent, ModalCloseDirective, CorrectionDetailsComponent, CorrectionStatusComponent, EnvironmentBadgeComponent, RiskBadgeComponent, PagerComponent],
  template: `
    <div class="d-flex flex-wrap align-items-end gap-2 mb-3">
      <h2 class="me-auto mb-0">Data corrections</h2>
      <select class="form-select form-select-sm w-auto" [(ngModel)]="query.status" (change)="load(0)" aria-label="Status">
        <option [ngValue]="undefined">Any status</option>
        @for (s of statuses; track s.value) { <option [ngValue]="s.value">{{ s.name }}</option> }
      </select>
      <input class="form-control form-control-sm w-auto" placeholder="Incident" [(ngModel)]="query.incidentReference" (keyup.enter)="load(0)" aria-label="Incident" />
      <div class="form-check ms-2">
        <input class="form-check-input" type="checkbox" id="mine" [(ngModel)]="query.onlyMine" (change)="load(0)" />
        <label class="form-check-label small" for="mine">Only mine</label>
      </div>
    </div>
    <div class="card">
      <div class="card-body p-0">
        <table class="table table-hover mb-0">
          <thead><tr><th>Created</th><th>Database</th><th>Change</th><th>Incident</th><th>Risk</th><th>Requester</th><th>Status</th></tr></thead>
          <tbody>
            @for (r of items(); track r.id) {
              <tr role="button" (click)="open(r)">
                <td class="small text-muted text-nowrap">{{ r.creationTime | shortDateTime }}</td>
                <td>{{ r.databaseContextName }} <sup-env-badge [environment]="r.environment" /></td>
                <td>{{ op(r.operation) }} <code>{{ r.tableName }}</code></td>
                <td>{{ r.incidentReference }}</td>
                <td><sup-risk-badge [level]="r.riskLevel" /></td>
                <td class="small">{{ r.requesterUserName }}</td>
                <td><sup-status [status]="r.status" /></td>
              </tr>
            } @empty { <tr><td colspan="7" class="text-muted p-3">No correction requests.</td></tr> }
          </tbody>
        </table>
      </div>
      <div class="card-footer d-flex justify-content-end">
        <sup-pager [total]="total()" [skip]="query.skipCount ?? 0" [pageSize]="query.maxResultCount ?? 20" [onChange]="pageChange" />
      </div>
    </div>

    <abp-modal [visible]="detailOpen()" (visibleChange)="detailOpen.set($event)" [options]="{ size: 'lg' }" [suppressUnsavedChangesWarning]="true">
      <ng-template #abpHeader><h5>Correction request</h5></ng-template>
      <ng-template #abpBody>
        @if (current(); as r) {
          <div class="d-flex flex-wrap gap-2 align-items-center mb-2">
            <sup-status [status]="r.status" /><sup-risk-badge [level]="r.riskLevel" />
            <span>{{ r.databaseContextName }}</span><sup-env-badge [environment]="r.environment" />
            <span class="text-muted small ms-auto">Incident {{ r.incidentReference }}</span>
          </div>
          <sup-correction-details [request]="r" />
          @if (r.approvals.length) {
            <h6 class="mt-3">Approvals</h6>
            <ul class="small mb-0">
              @for (a of r.approvals; track $index) {
                <li>{{ decision(a.decision) }} by {{ a.approverUserName }} on {{ a.decisionTime | shortDateTime }} @if (a.comment) { · "{{ a.comment }}" }</li>
              }
            </ul>
          }
          @if (r.executionError) { <div class="alert alert-danger mt-3 mb-0 small">{{ r.executionError }}</div> }
          @if (r.status === CorrectionStatus.Executed) { <div class="alert alert-success mt-3 mb-0 small">Executed @if (r.executedTime) { {{ r.executedTime | shortDateTime }} }. {{ r.affectedRows }} row(s) affected.</div> }

          @if (r.status === CorrectionStatus.Approved && r.isMine) {
            <hr />
            <div class="form-check">
              <input class="form-check-input" type="checkbox" id="exec-confirm" [(ngModel)]="confirmed" />
              <label class="form-check-label" for="exec-confirm">Run this approved change now.</label>
            </div>
            @if (r.isProduction) {
              <label class="form-label mt-2" for="exec-code">Type the database code to confirm this <strong class="text-danger">production</strong> change.</label>
              <input id="exec-code" class="form-control" autocomplete="off" [(ngModel)]="code" />
            }
          }
        }
      </ng-template>
      <ng-template #abpFooter>
        @if (current(); as r) {
          @if (r.isMine && (r.status === CorrectionStatus.Draft || r.status === CorrectionStatus.PendingApproval || r.status === CorrectionStatus.Approved)) {
            <button type="button" class="btn btn-outline-danger me-auto" (click)="cancel(r)" [disabled]="busy()">Cancel request</button>
          }
          @if (r.status === CorrectionStatus.Approved && r.isMine) {
            <button type="button" class="btn btn-danger" [disabled]="!confirmed || busy() || (r.isProduction && !code.trim())" (click)="execute(r)">Run change</button>
          }
        }
        <button type="button" class="btn btn-secondary" abpClose>Close</button>
      </ng-template>
    </abp-modal>
  `,
})
export class CorrectionsComponent implements OnInit {
  private api = inject(SupportalApiService);
  private toaster = inject(ToasterService);
  private config = inject(ConfigStateService);

  protected items = signal<CorrectionRequest[]>([]);
  protected total = signal(0);
  protected current = signal<(CorrectionRequest & { isMine: boolean }) | null>(null);
  protected busy = signal(false);
  protected detailOpen = signal(false);
  protected confirmed = false;
  protected code = '';
  protected query: GetCorrectionsInput = { onlyMine: true, skipCount: 0, maxResultCount: 20 };
  protected statuses = enumOptions(CorrectionStatus);
  protected readonly CorrectionStatus = CorrectionStatus;

  ngOnInit(): void {
    this.load(0);
  }

  load(skip: number): void {
    this.query.skipCount = skip;
    this.api.getCorrections(this.query).subscribe(r => {
      this.items.set(r.items);
      this.total.set(r.totalCount);
    });
  }

  protected pageChange = (skip: number) => this.load(skip);

  open(r: CorrectionRequest): void {
    this.confirmed = false;
    this.code = '';
    this.api.getCorrection(r.id).subscribe(full => {
      this.current.set({ ...full, isMine: full.requesterId === this.config.getOne('currentUser')?.id });
      this.detailOpen.set(true);
    });
  }

  execute(r: CorrectionRequest): void {
    this.busy.set(true);
    this.api
      .executeCorrection(r.id, { confirmed: this.confirmed, confirmationCode: this.code || null })
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(result => {
        if (result.status === CorrectionStatus.Executed) this.toaster.success(`Change applied. ${result.affectedRows ?? 0} row(s) affected.`);
        else this.toaster.error(result.executionError ?? 'The change failed and nothing was written.');
        this.current.set({ ...result, isMine: true });
        this.load(this.query.skipCount ?? 0);
      });
  }

  cancel(r: CorrectionRequest): void {
    this.busy.set(true);
    this.api
      .cancelCorrection(r.id)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(() => {
        this.detailOpen.set(false);
        this.load(this.query.skipCount ?? 0);
      });
  }

  protected op = (o: CorrectionOperationType) => enumName(CorrectionOperationType, o);
  protected decision = (d: ApprovalDecision) => enumName(ApprovalDecision, d);
}
