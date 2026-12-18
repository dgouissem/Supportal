import { Component, computed, input } from '@angular/core';
import {
  CorrectionStatus, DatabaseAvailabilityStatus, DatabaseEnvironment, OperationOutcome, QueryVersionStatus, RiskLevel,
  enumName,
} from '../core/enums';

@Component({
  selector: 'sup-risk-badge',
  template: `<span class="badge" [class]="css()">{{ label() }} risk</span>`,
})
export class RiskBadgeComponent {
  readonly level = input.required<RiskLevel>();
  protected label = computed(() => enumName(RiskLevel, this.level()));
  protected css = computed(() =>
    ['badge', this.level() === RiskLevel.High ? 'bg-danger' : this.level() === RiskLevel.Medium ? 'bg-warning text-dark' : 'bg-success'].join(' '));
}

@Component({
  selector: 'sup-env-badge',
  template: `<span [class]="css()">{{ label() }}</span>`,
})
export class EnvironmentBadgeComponent {
  readonly environment = input.required<DatabaseEnvironment>();
  protected label = computed(() => enumName(DatabaseEnvironment, this.environment()));
  protected css = computed(() => {
    switch (this.environment()) {
      case DatabaseEnvironment.Production: return 'badge bg-danger';
      case DatabaseEnvironment.Staging: return 'badge bg-warning text-dark';
      case DatabaseEnvironment.Testing: return 'badge bg-info text-dark';
      default: return 'badge bg-secondary';
    }
  });
}

@Component({
  selector: 'sup-availability',
  template: `<span [class]="css()"><i class="fa fa-circle me-1"></i>{{ label() }}</span>`,
})
export class AvailabilityComponent {
  readonly status = input.required<DatabaseAvailabilityStatus>();
  protected label = computed(() => enumName(DatabaseAvailabilityStatus, this.status()));
  protected css = computed(() => {
    switch (this.status()) {
      case DatabaseAvailabilityStatus.Available: return 'text-success';
      case DatabaseAvailabilityStatus.Degraded: return 'text-warning';
      case DatabaseAvailabilityStatus.Unavailable: return 'text-danger';
      default: return 'text-muted';
    }
  });
}

@Component({
  selector: 'sup-status',
  template: `<span [class]="css()">{{ label() }}</span>`,
})
export class CorrectionStatusComponent {
  readonly status = input.required<CorrectionStatus>();
  protected label = computed(() => enumName(CorrectionStatus, this.status()));
  protected css = computed(() => {
    switch (this.status()) {
      case CorrectionStatus.Executed: return 'badge bg-success';
      case CorrectionStatus.Failed:
      case CorrectionStatus.Rejected: return 'badge bg-danger';
      case CorrectionStatus.PendingApproval: return 'badge bg-warning text-dark';
      case CorrectionStatus.Approved: return 'badge bg-primary';
      default: return 'badge bg-secondary';
    }
  });
}

@Component({
  selector: 'sup-outcome',
  template: `<span [class]="css()">{{ label() }}</span>`,
})
export class OutcomeComponent {
  readonly outcome = input.required<OperationOutcome>();
  protected label = computed(() => enumName(OperationOutcome, this.outcome()));
  protected css = computed(() =>
    this.outcome() === OperationOutcome.Succeeded ? 'badge bg-success' : this.outcome() === OperationOutcome.Denied ? 'badge bg-dark' : 'badge bg-danger');
}

@Component({
  selector: 'sup-version-status',
  template: `<span [class]="css()">{{ label() }}</span>`,
})
export class VersionStatusComponent {
  readonly status = input.required<QueryVersionStatus>();
  protected label = computed(() => enumName(QueryVersionStatus, this.status()));
  protected css = computed(() => {
    switch (this.status()) {
      case QueryVersionStatus.Approved: return 'badge bg-success';
      case QueryVersionStatus.PendingApproval: return 'badge bg-warning text-dark';
      case QueryVersionStatus.Rejected: return 'badge bg-danger';
      default: return 'badge bg-secondary';
    }
  });
}

/** Simple pager for server-side paging. */
@Component({
  selector: 'sup-pager',
  template: `
    @if (total() > 0) {
      <div class="d-flex align-items-center gap-2 small">
        <span class="text-muted">{{ from() }}–{{ to() }} of {{ total() }}</span>
        <button type="button" class="btn btn-sm btn-outline-secondary" [disabled]="skip() === 0" (click)="go(-1)">
          <i class="fa fa-chevron-left"></i>
        </button>
        <button type="button" class="btn btn-sm btn-outline-secondary" [disabled]="to() >= total()" (click)="go(1)">
          <i class="fa fa-chevron-right"></i>
        </button>
      </div>
    }
  `,
})
export class PagerComponent {
  readonly total = input.required<number>();
  readonly skip = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly onChange = input.required<(skip: number) => void>();
  protected from = computed(() => this.skip() + 1);
  protected to = computed(() => Math.min(this.skip() + this.pageSize(), this.total()));
  go(direction: number): void {
    this.onChange()(Math.max(0, this.skip() + direction * this.pageSize()));
  }
}

export const SHARED_UI = [
  RiskBadgeComponent, EnvironmentBadgeComponent, AvailabilityComponent, CorrectionStatusComponent, OutcomeComponent,
  VersionStatusComponent, PagerComponent,
];

/** Pretty-prints a JSON string for display; returns the input if it isn't JSON. */
export function prettyJson(value?: string | null): string {
  if (!value) {
    return '';
  }
  try {
    return JSON.stringify(JSON.parse(value), null, 2);
  } catch {
    return value;
  }
}

export function downloadBlob(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
