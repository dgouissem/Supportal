import { PermissionDirective, ShortDateTimePipe } from '@abp/ng.core';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { CorrectionOperationType, DatabaseEnvironment, QueryExecutionStatus, enumName, enumOptions } from '../../core/enums';
import { Dashboard, DashboardFilter } from '../../core/models';
import { SupportalApiService } from '../../core/supportal-api.service';
import { EnvironmentBadgeComponent, OutcomeComponent, RiskBadgeComponent } from '../../shared/ui';

@Component({
  selector: 'sup-dashboard',
  imports: [FormsModule, RouterLink, ShortDateTimePipe, PermissionDirective, EnvironmentBadgeComponent, OutcomeComponent, RiskBadgeComponent],
  template: `
    <div class="d-flex flex-wrap align-items-end gap-2 mb-3">
      <h2 class="me-auto mb-0">Dashboard</h2>
      <select class="form-select form-select-sm w-auto" [(ngModel)]="filter.applicationName" (change)="load()" aria-label="Application">
        <option [ngValue]="undefined">All applications</option>
        @for (a of data()?.applications ?? []; track a) { <option [ngValue]="a">{{ a }}</option> }
      </select>
      <select class="form-select form-select-sm w-auto" [(ngModel)]="filter.environment" (change)="load()" aria-label="Environment">
        <option [ngValue]="undefined">All environments</option>
        @for (e of environments; track e.value) { <option [ngValue]="e.value">{{ e.name }}</option> }
      </select>
    </div>

    @if (data(); as d) {
      @if (d.emergencyReadOnly || !d.writesEnabled) {
        <div class="alert alert-danger">
          <i class="fa fa-ban me-1"></i>
          @if (d.emergencyReadOnly) { <strong>Emergency read-only is on.</strong> } @else { <strong>Writes are disabled.</strong> }
          No changes can be made to any database until an administrator turns it off.
        </div>
      }

      <div class="row g-3 mb-3">
        @for (tile of tiles(d); track tile.label) {
          <div class="col-6 col-md-4 col-xl">
            <div class="card h-100 mb-0">
              <div class="card-body">
                <div class="text-muted small">{{ tile.label }}</div>
                <div class="fs-3 fw-semibold" [class]="tile.css">{{ tile.value }}</div>
              </div>
            </div>
          </div>
        }
      </div>

      <div class="row g-3">
        <div class="col-xl-6">
          <div class="card h-100">
            <div class="card-header d-flex"><span class="me-auto">Waiting for approval</span>
              <a *abpPermission="'Supportal.DataCorrection.Approve'" routerLink="/approvals" class="small">Open approvals</a></div>
            <div class="card-body p-0">
              <table class="table table-sm mb-0">
                <tbody>
                  @for (r of d.pendingApprovalItems; track r.id) {
                    <tr>
                      <td>{{ r.databaseContextName }} <sup-env-badge [environment]="r.environment" /></td>
                      <td>{{ op(r.operation) }} {{ r.tableName }}</td>
                      <td><sup-risk-badge [level]="r.riskLevel" /></td>
                      <td class="text-muted small">{{ r.requesterUserName }}</td>
                    </tr>
                  } @empty { <tr><td class="text-muted p-3">Nothing is waiting.</td></tr> }
                </tbody>
              </table>
            </div>
          </div>
        </div>
        <div class="col-xl-6">
          <div class="card h-100">
            <div class="card-header">Recent changes</div>
            <div class="card-body p-0">
              <table class="table table-sm mb-0">
                <tbody>
                  @for (m of d.recentModifications; track m.id) {
                    <tr>
                      <td class="small text-muted text-nowrap">{{ m.creationTime | shortDateTime }}</td>
                      <td>{{ m.databaseContextName }}</td>
                      <td>{{ op(m.operation) }} {{ m.tableName }}</td>
                      <td class="small">{{ m.userName }}</td>
                      <td><sup-outcome [outcome]="m.outcome" /></td>
                    </tr>
                  } @empty { <tr><td class="text-muted p-3">No changes yet.</td></tr> }
                </tbody>
              </table>
            </div>
          </div>
        </div>
        <div class="col-12">
          <div class="card">
            <div class="card-header">Recent query runs</div>
            <div class="card-body p-0">
              <table class="table table-sm mb-0">
                <thead><tr><th>When</th><th>Database</th><th>Query</th><th>User</th><th>Rows</th><th>Duration</th><th>Status</th></tr></thead>
                <tbody>
                  @for (e of d.recentExecutions; track e.id) {
                    <tr>
                      <td class="small text-muted text-nowrap">{{ e.creationTime | shortDateTime }}</td>
                      <td>{{ e.databaseContextName }}</td>
                      <td><code>{{ e.queryCode }}</code> v{{ e.queryVersionNumber }} @if (e.isExport) { <span class="badge bg-info text-dark">export</span> }</td>
                      <td class="small">{{ e.userName }}</td>
                      <td>{{ e.rowCount }}</td>
                      <td>{{ e.durationMilliseconds }} ms</td>
                      <td [class.text-danger]="e.status !== 0">{{ execStatus(e.status) }}</td>
                    </tr>
                  } @empty { <tr><td colspan="7" class="text-muted p-3">No queries have run yet.</td></tr> }
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>
    }
  `,
})
export class DashboardComponent implements OnInit {
  private api = inject(SupportalApiService);

  protected data = signal<Dashboard | null>(null);
  protected filter: DashboardFilter = {};
  protected environments = enumOptions(DatabaseEnvironment);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.api.getDashboard(this.filter).subscribe(d => this.data.set(d));
  }

  protected tiles(d: Dashboard) {
    return [
      { label: 'Database contexts', value: d.totalContexts, css: '' },
      { label: 'Available', value: d.availableContexts, css: 'text-success' },
      { label: 'Unavailable', value: d.unavailableContexts, css: d.unavailableContexts ? 'text-danger' : '' },
      { label: 'Authorized tables', value: d.authorizedTables, css: '' },
      { label: 'Predefined queries', value: d.predefinedQueries, css: '' },
      { label: 'Pending approvals', value: d.pendingApprovals, css: d.pendingApprovals ? 'text-warning' : '' },
      { label: 'Failures (7 days)', value: d.failedOperationsLast7Days, css: d.failedOperationsLast7Days ? 'text-danger' : '' },
    ];
  }

  protected op = (o: CorrectionOperationType) => enumName(CorrectionOperationType, o);
  protected execStatus = (s: QueryExecutionStatus) => enumName(QueryExecutionStatus, s);
}
