import { ConfigStateService, ShortDateTimePipe } from '@abp/ng.core';
import { ModalCloseDirective, ModalComponent, ToasterService } from '@abp/ng.theme.shared';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { CorrectionOperationType, enumName } from '../../core/enums';
import { CorrectionRequest, GetCorrectionsInput } from '../../core/models';
import { SupportalApiService } from '../../core/supportal-api.service';
import { CorrectionDetailsComponent } from '../../shared/correction-details.component';
import { CorrectionStatusComponent, EnvironmentBadgeComponent, PagerComponent, RiskBadgeComponent } from '../../shared/ui';

/**
 * Approval center. Approvers see high-risk requests for databases where they hold the approve grant. The server
 * refuses self-approval and binds the approval to the exact payload and context configuration shown here.
 */
@Component({
  selector: 'sup-approvals',
  imports: [FormsModule, ShortDateTimePipe, ModalComponent, ModalCloseDirective, CorrectionDetailsComponent, CorrectionStatusComponent, EnvironmentBadgeComponent, RiskBadgeComponent, PagerComponent],
  template: `
    <h2>Approvals</h2>
    <ul class="nav nav-tabs mb-3">
      <li class="nav-item"><button type="button" class="nav-link" [class.active]="tab() === 'pending'" (click)="switchTab('pending')">Waiting for me</button></li>
      <li class="nav-item"><button type="button" class="nav-link" [class.active]="tab() === 'history'" (click)="switchTab('history')">History</button></li>
    </ul>
    <div class="card">
      <div class="card-body p-0">
        <table class="table table-hover mb-0">
          <thead><tr><th>Requested</th><th>Database</th><th>Change</th><th>Incident</th><th>Risk</th><th>Requester</th><th>Status</th></tr></thead>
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
            } @empty { <tr><td colspan="7" class="text-muted p-3">{{ tab() === 'pending' ? 'Nothing is waiting for your approval.' : 'No history yet.' }}</td></tr> }
          </tbody>
        </table>
      </div>
      <div class="card-footer d-flex justify-content-end">
        <sup-pager [total]="total()" [skip]="query.skipCount ?? 0" [pageSize]="query.maxResultCount ?? 20" [onChange]="pageChange" />
      </div>
    </div>

    <abp-modal [visible]="detailOpen()" (visibleChange)="detailOpen.set($event)" [options]="{ size: 'lg' }" [suppressUnsavedChangesWarning]="true">
      <ng-template #abpHeader><h5>Review request</h5></ng-template>
      <ng-template #abpBody>
        @if (current(); as r) {
          <div class="d-flex flex-wrap gap-2 align-items-center mb-2">
            <sup-risk-badge [level]="r.riskLevel" />
            <span>{{ r.databaseContextName }} ({{ r.applicationName }})</span><sup-env-badge [environment]="r.environment" />
            <span class="small text-muted ms-auto">Requested by {{ r.requesterUserName }} · incident {{ r.incidentReference }}</span>
          </div>
          <sup-correction-details [request]="r" />
          @if (isOwn(r)) {
            <div class="alert alert-info mt-3 mb-0 small">You requested this change, so someone else has to approve it.</div>
          } @else if (r.status === 1) {
            <label class="form-label mt-3" for="comment">Comment</label>
            <textarea id="comment" class="form-control" rows="2" maxlength="1024" [(ngModel)]="comment"></textarea>
          }
        }
      </ng-template>
      <ng-template #abpFooter>
        @if (current(); as r) {
          @if (r.status === 1 && !isOwn(r)) {
            <button type="button" class="btn btn-outline-danger me-auto" [disabled]="busy() || !comment.trim()" (click)="decide(r, false)"
              title="A comment is required to reject">Reject</button>
            <button type="button" class="btn btn-success" [disabled]="busy()" (click)="decide(r, true)">Approve</button>
          }
        }
        <button type="button" class="btn btn-secondary" abpClose>Close</button>
      </ng-template>
    </abp-modal>
  `,
})
export class ApprovalsComponent implements OnInit {
  private api = inject(SupportalApiService);
  private toaster = inject(ToasterService);
  private config = inject(ConfigStateService);

  protected tab = signal<'pending' | 'history'>('pending');
  protected items = signal<CorrectionRequest[]>([]);
  protected total = signal(0);
  protected current = signal<CorrectionRequest | null>(null);
  protected busy = signal(false);
  protected detailOpen = signal(false);
  protected comment = '';
  protected query: GetCorrectionsInput = { skipCount: 0, maxResultCount: 20 };

  ngOnInit(): void {
    this.load(0);
  }

  switchTab(tab: 'pending' | 'history'): void {
    this.tab.set(tab);
    this.load(0);
  }

  load(skip: number): void {
    this.query.skipCount = skip;
    const call = this.tab() === 'pending' ? this.api.getPendingApprovals(this.query) : this.api.getApprovalHistory(this.query);
    call.subscribe(r => {
      this.items.set(r.items);
      this.total.set(r.totalCount);
    });
  }

  protected pageChange = (skip: number) => this.load(skip);

  open(r: CorrectionRequest): void {
    this.comment = '';
    this.api.getCorrection(r.id).subscribe(full => {
      this.current.set(full);
      this.detailOpen.set(true);
    });
  }

  protected isOwn(r: CorrectionRequest): boolean {
    return r.requesterId === this.config.getOne('currentUser')?.id;
  }

  decide(r: CorrectionRequest, approve: boolean): void {
    this.busy.set(true);
    (approve ? this.api.approve(r.id, this.comment) : this.api.reject(r.id, this.comment))
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(() => {
        this.toaster.success(approve ? 'Approved. The requester can now run it.' : 'Rejected.');
        this.detailOpen.set(false);
        this.load(this.query.skipCount ?? 0);
      });
  }

  protected op = (o: CorrectionOperationType) => enumName(CorrectionOperationType, o);
}
