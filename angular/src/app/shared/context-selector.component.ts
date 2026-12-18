import { Component, computed, inject } from '@angular/core';
import { NgbDropdownModule } from '@ng-bootstrap/ng-bootstrap';
import { ContextStateService } from '../core/context-state.service';
import { SelectableDatabaseContext } from '../core/models';
import { AvailabilityComponent, EnvironmentBadgeComponent } from './ui';

/** Global context selector shown in the top toolbar. */
@Component({
  selector: 'sup-context-selector',
  imports: [NgbDropdownModule, EnvironmentBadgeComponent, AvailabilityComponent],
  template: `
    @if (state.loaded()) {
      <div ngbDropdown class="d-inline-block" placement="bottom-end">
        <button type="button" ngbDropdownToggle id="sup-context-toggle"
          class="btn btn-sm" [class.btn-danger]="state.isProduction()" [class.btn-outline-primary]="!state.isProduction()">
          <i class="fa fa-database me-1"></i>
          @if (state.selected(); as c) {
            {{ c.code }}
            @if (c.isProduction) { <strong class="ms-1">PRODUCTION</strong> }
          } @else {
            Select a database
          }
        </button>
        <div ngbDropdownMenu aria-labelledby="sup-context-toggle" class="p-0" style="min-width: 22rem; max-height: 70vh; overflow:auto">
          @for (group of groups(); track group.application) {
            <h6 class="dropdown-header">{{ group.application }}</h6>
            @for (c of group.contexts; track c.id) {
              <button type="button" ngbDropdownItem (click)="state.select(c.id)" [class.active]="c.id === state.selectedId()">
                <div class="d-flex justify-content-between align-items-center gap-2">
                  <span><strong>{{ c.code }}</strong> <span class="text-muted">{{ c.name }}</span></span>
                  <sup-env-badge [environment]="c.environment" />
                </div>
                <div class="small d-flex gap-2">
                  <sup-availability [status]="c.availability" />
                  @if (c.isWriteDisabled) { <span class="text-warning">writes disabled</span> }
                  @if (!c.canUpdate && !c.canCreate && !c.canDelete) { <span class="text-muted">read-only</span> }
                </div>
              </button>
            }
          } @empty {
            <div class="p-3 text-muted">You have no database contexts. Ask an administrator for access.</div>
          }
          <div class="dropdown-divider m-0"></div>
          <button type="button" ngbDropdownItem (click)="state.refresh()"><i class="fa fa-sync me-1"></i>Refresh</button>
        </div>
      </div>
    }
  `,
})
export class ContextSelectorComponent {
  protected state = inject(ContextStateService);

  protected groups = computed(() => {
    const map = new Map<string, SelectableDatabaseContext[]>();
    for (const c of this.state.available()) {
      map.set(c.applicationName, [...(map.get(c.applicationName) ?? []), c]);
    }
    return [...map.entries()]
      .sort(([a], [b]) => a.localeCompare(b))
      .map(([application, contexts]) => ({ application, contexts }));
  });
}
