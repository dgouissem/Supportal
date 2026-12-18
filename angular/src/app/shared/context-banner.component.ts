import { Component, inject, input } from '@angular/core';
import { ContextStateService } from '../core/context-state.service';
import { EnvironmentBadgeComponent } from './ui';

/**
 * Shown at the top of every context-scoped page: which database the user is working in, with a red banner for
 * production. When nothing is selected the page content is replaced by a prompt.
 */
@Component({
  selector: 'sup-context-banner',
  imports: [EnvironmentBadgeComponent],
  template: `
    @if (state.selected(); as c) {
      <div class="alert d-flex flex-wrap align-items-center gap-2 py-2 mb-3"
        [class.alert-danger]="c.isProduction" [class.alert-secondary]="!c.isProduction" role="status">
        @if (c.isProduction) { <i class="fa fa-exclamation-triangle"></i><strong>PRODUCTION</strong> }
        <span><strong>{{ c.code }}</strong> · {{ c.displayPath }}</span>
        <sup-env-badge [environment]="c.environment" />
        @if (c.isWriteDisabled) { <span class="badge bg-warning text-dark">Writes disabled</span> }
        <span class="ms-auto small text-muted">{{ title() }}</span>
      </div>
      <ng-content />
    } @else {
      <div class="card">
        <div class="card-body text-center py-5">
          <i class="fa fa-database fa-2x text-muted mb-3"></i>
          <h5>Select a database to continue</h5>
          <p class="text-muted mb-0">Use the database selector in the top bar. Supportal only works with one database at a time.</p>
        </div>
      </div>
    }
  `,
})
export class ContextBannerComponent {
  protected state = inject(ContextStateService);
  readonly title = input<string>('');
}
