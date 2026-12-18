import { ToasterService } from '@abp/ng.theme.shared';
import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { CorrectionOperationType, CorrectionStatus, enumName } from '../core/enums';
import { CorrectionPreview, CorrectionRequest } from '../core/models';
import { SupportalApiService } from '../core/supportal-api.service';
import { CorrectionDetailsComponent } from './correction-details.component';
import { RiskBadgeComponent } from './ui';

/**
 * Step two of every change: shows the before/after preview with the computed risk and asks for the required
 * confirmation. Production requires typing the context code. High risk is submitted for approval instead of run.
 */
@Component({
  selector: 'sup-correction-review',
  imports: [FormsModule, RiskBadgeComponent, CorrectionDetailsComponent],
  template: `
    @let p = preview();
    <div class="d-flex flex-wrap gap-2 align-items-center mb-2">
      <strong>{{ operation() }}</strong>
      @if (p.request.tableName) { <code>{{ p.request.schemaName }}.{{ p.request.tableName }}</code> }
      <sup-risk-badge [level]="p.riskLevel" />
      <span class="text-muted small">Incident {{ p.request.incidentReference }} · at most {{ p.maxAffectedRecords }} row(s)</span>
    </div>

    <sup-correction-details [request]="p.request" />

    @if (p.requiresApproval) {
      <div class="alert alert-warning mt-3 mb-2">
        <i class="fa fa-user-check me-1"></i>
        This change is high risk. It will be sent for approval to someone else, and you run it once it is approved.
      </div>
    } @else if (p.requiresConfirmation) {
      <div class="mt-3">
        <div class="form-check">
          <input class="form-check-input" type="checkbox" id="sup-confirm" [(ngModel)]="confirmed" />
          <label class="form-check-label" for="sup-confirm">I have reviewed the change above and want to apply it.</label>
        </div>
        @if (p.confirmationCode) {
          <label class="form-label mt-2" for="sup-code">
            This is a <strong class="text-danger">production</strong> database. Type <code>{{ p.confirmationCode }}</code> to confirm.
          </label>
          <input id="sup-code" class="form-control" autocomplete="off" [(ngModel)]="code" />
        }
      </div>
    }

    <div class="d-flex justify-content-end gap-2 mt-3">
      <button type="button" class="btn btn-outline-secondary" (click)="cancel()" [disabled]="busy()">Discard</button>
      <button type="button" class="btn" [class.btn-danger]="p.request.isProduction" [class.btn-primary]="!p.request.isProduction"
        [disabled]="!canSubmit() || busy()" (click)="submit()">
        @if (busy()) { <i class="fa fa-spinner fa-spin me-1"></i> }
        {{ p.requiresApproval ? 'Submit for approval' : 'Apply change' }}
      </button>
    </div>
  `,
})
export class CorrectionReviewComponent {
  private api = inject(SupportalApiService);
  private toaster = inject(ToasterService);

  readonly preview = input.required<CorrectionPreview>();
  readonly done = output<CorrectionRequest | null>();

  protected confirmed = false;
  protected code = '';
  protected busy = signal(false);

  protected operation = computed(() => enumName(CorrectionOperationType, this.preview().request.operation));

  protected canSubmit(): boolean {
    const p = this.preview();
    if (p.requiresApproval || !p.requiresConfirmation) {
      return true;
    }
    return this.confirmed && (!p.confirmationCode || this.code.trim() === p.confirmationCode);
  }

  submit(): void {
    const p = this.preview();
    this.busy.set(true);
    this.api
      .submitCorrection(p.request.id, { confirmed: this.confirmed || !p.requiresConfirmation, confirmationCode: this.code || null, executeImmediately: true })
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(result => {
        if (result.status === CorrectionStatus.Executed) {
          this.toaster.success(`Change applied. ${result.affectedRows ?? 0} row(s) affected.`);
        } else if (result.status === CorrectionStatus.PendingApproval) {
          this.toaster.info('Sent for approval. You can follow it under Data corrections.');
        } else if (result.status === CorrectionStatus.Failed) {
          this.toaster.error(result.executionError ?? 'The change failed and nothing was written.', 'Change failed');
        }
        this.done.emit(result);
      });
  }

  cancel(): void {
    this.api.cancelCorrection(this.preview().request.id).subscribe({ complete: () => this.done.emit(null), error: () => this.done.emit(null) });
  }
}
