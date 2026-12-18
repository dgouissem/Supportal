import { ShortDateTimePipe } from '@abp/ng.core';
import { ModalComponent } from '@abp/ng.theme.shared';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { ContextStateService } from '../../core/context-state.service';
import { QueryExecutionStatus, QueryKind, QueryParameterType, enumName } from '../../core/enums';
import { CatalogQuery, CorrectionPreview, QueryExecutionLog, QueryParameter, QueryResult, StringMap } from '../../core/models';
import { SupportalApiService } from '../../core/supportal-api.service';
import { ContextBannerComponent } from '../../shared/context-banner.component';
import { CorrectionReviewComponent } from '../../shared/correction-review.component';
import { PagerComponent, RiskBadgeComponent, downloadBlob } from '../../shared/ui';

/**
 * Query catalog: only approved, active versions of predefined queries for the selected database. Users fill in
 * typed parameters; there is no way to type SQL. Modification queries go through the correction workflow.
 */
@Component({
  selector: 'sup-query-catalog',
  imports: [FormsModule, ShortDateTimePipe, ContextBannerComponent, RiskBadgeComponent, PagerComponent, ModalComponent, CorrectionReviewComponent],
  template: `
    <h2>Query catalog</h2>
    <sup-context-banner title="Approved queries only">
      <div class="row g-3">
        <div class="col-lg-4">
          <div class="card">
            <div class="card-body p-2">
              <input class="form-control form-control-sm mb-2" placeholder="Search queries" [(ngModel)]="filter" (keyup.enter)="loadCatalog()" aria-label="Search queries" />
              <div class="list-group list-group-flush">
                @for (q of queries(); track q.id) {
                  <button type="button" class="list-group-item list-group-item-action" [class.active]="q.id === selected()?.id" (click)="choose(q)">
                    <div class="d-flex justify-content-between">
                      <strong>{{ q.name }}</strong>
                      @if (q.kind === QueryKind.Modification) { <span class="badge bg-warning text-dark">changes data</span> }
                    </div>
                    <div class="small" [class.text-muted]="q.id !== selected()?.id">{{ q.category }} · <code>{{ q.code }}</code> v{{ q.versionNumber }}</div>
                  </button>
                } @empty { <div class="text-muted small p-2">No approved queries for this database.</div> }
              </div>
            </div>
          </div>
        </div>
        <div class="col-lg-8">
          @if (selected(); as q) {
            <div class="card">
              <div class="card-header d-flex align-items-center gap-2">
                <strong class="me-auto">{{ q.name }}</strong>
                <sup-risk-badge [level]="q.riskLevel" />
              </div>
              <div class="card-body">
                @if (q.description) { <p>{{ q.description }}</p> }
                @if (q.businessPurpose) { <p class="small text-muted">Purpose: {{ q.businessPurpose }}</p> }
                <form #f="ngForm" (ngSubmit)="run(0)">
                  <div class="row g-2">
                    @for (p of q.parameters; track p.name) {
                      <div class="col-md-6">
                        <label class="form-label small mb-0" [for]="'p-' + p.name">{{ p.displayName || p.name }} @if (p.isRequired) { <span class="text-danger">*</span> }</label>
                        @if (allowed(p).length) {
                          <select class="form-select form-select-sm" [id]="'p-' + p.name" [name]="p.name" [(ngModel)]="params[p.name]" [required]="p.isRequired">
                            @if (!p.isRequired) { <option [ngValue]="null"></option> }
                            @for (v of allowed(p); track v) { <option [ngValue]="v">{{ v }}</option> }
                          </select>
                        } @else if (p.dataType === QueryParameterType.Boolean) {
                          <select class="form-select form-select-sm" [id]="'p-' + p.name" [name]="p.name" [(ngModel)]="params[p.name]" [required]="p.isRequired">
                            <option value="true">true</option><option value="false">false</option>
                          </select>
                        } @else {
                          <input class="form-control form-control-sm" [id]="'p-' + p.name" [name]="p.name" [(ngModel)]="params[p.name]"
                            [type]="inputType(p)" [required]="p.isRequired" [attr.maxlength]="p.maxLength ?? null"
                            [attr.min]="p.minValue ?? null" [attr.max]="p.maxValue ?? null" [pattern]="p.validationRegex ?? ''" />
                        }
                        @if (p.description) { <div class="form-text">{{ p.description }}</div> }
                      </div>
                    }
                  </div>

                  @if (q.kind === QueryKind.Modification) {
                    <div class="row g-2 mt-1">
                      <div class="col-md-4">
                        <label class="form-label small mb-0" for="incident">Incident or ticket <span class="text-danger">*</span></label>
                        <input class="form-control form-control-sm" id="incident" name="incident" required [(ngModel)]="incident" />
                      </div>
                      <div class="col-md-8">
                        <label class="form-label small mb-0" for="justification">Justification <span class="text-danger">*</span></label>
                        <input class="form-control form-control-sm" id="justification" name="justification" required [(ngModel)]="justification" />
                      </div>
                    </div>
                    <button type="button" class="btn btn-warning mt-3" [disabled]="f.invalid || busy() || !canChange()" (click)="prepareChange()">
                      Review the change
                    </button>
                    @if (!canChange()) { <div class="small text-muted mt-1">Writes are disabled for this database.</div> }
                  } @else {
                    <div class="d-flex gap-2 mt-3">
                      <button type="submit" class="btn btn-primary" [disabled]="f.invalid || busy()">
                        @if (busy()) { <i class="fa fa-spinner fa-spin me-1"></i> } Run
                      </button>
                      @if (q.canExport) {
                        <button type="button" class="btn btn-outline-secondary" [disabled]="f.invalid || busy()" (click)="export()"><i class="fa fa-download me-1"></i>Export CSV</button>
                      }
                    </div>
                  }
                </form>
              </div>
            </div>

            @if (result(); as r) {
              <div class="card">
                <div class="card-header small d-flex gap-3">
                  <span>{{ r.totalCount }} row(s) · {{ r.elapsedMilliseconds }} ms · version {{ r.versionNumber }}</span>
                  @if (r.truncated) { <span class="text-warning">Result truncated at the query's row limit.</span> }
                </div>
                <div class="card-body">
                  <div class="table-responsive">
                    <table class="table table-sm table-striped">
                      <thead><tr>@for (c of r.columns; track $index) { <th>{{ c }}</th> }</tr></thead>
                      <tbody>
                        @for (row of r.rows; track $index) {
                          <tr>@for (v of row; track $index) { <td [class.text-muted]="v === null">{{ v ?? 'null' }}</td> }</tr>
                        }
                      </tbody>
                    </table>
                  </div>
                  <div class="d-flex justify-content-end">
                    <sup-pager [total]="r.totalCount" [skip]="skip" [pageSize]="pageSize" [onChange]="pageChange" />
                  </div>
                </div>
              </div>
            }

            <div class="card">
              <div class="card-header">My recent runs of this query</div>
              <div class="card-body p-0">
                <table class="table table-sm mb-0">
                  <tbody>
                    @for (e of history(); track e.id) {
                      <tr>
                        <td class="small text-muted">{{ e.creationTime | shortDateTime }}</td>
                        <td>v{{ e.queryVersionNumber }}</td>
                        <td class="small font-monospace text-truncate" style="max-width: 20rem">{{ e.parametersJson }}</td>
                        <td>{{ e.rowCount }} rows</td>
                        <td [class.text-danger]="e.status !== 0">{{ status(e.status) }} @if (e.isExport) { (export) }</td>
                      </tr>
                    } @empty { <tr><td class="text-muted p-3">No runs yet.</td></tr> }
                  </tbody>
                </table>
              </div>
            </div>
          } @else {
            <div class="text-muted p-4">Choose a query on the left.</div>
          }
        </div>
      </div>
    </sup-context-banner>

    <abp-modal [visible]="reviewOpen()" (visibleChange)="reviewOpen.set($event)" [options]="{ size: 'lg' }" [suppressUnsavedChangesWarning]="true">
      <ng-template #abpHeader><h5>Review the change</h5></ng-template>
      <ng-template #abpBody>
        @if (preview(); as p) { <sup-correction-review [preview]="p" (done)="reviewOpen.set(false)" /> }
      </ng-template>
    </abp-modal>
  `,
})
export class QueryCatalogComponent {
  private api = inject(SupportalApiService);
  protected state = inject(ContextStateService);

  protected queries = signal<CatalogQuery[]>([]);
  protected selected = signal<CatalogQuery | null>(null);
  protected result = signal<QueryResult | null>(null);
  protected history = signal<QueryExecutionLog[]>([]);
  protected preview = signal<CorrectionPreview | null>(null);
  protected busy = signal(false);
  protected reviewOpen = signal(false);
  protected filter = '';
  protected params: StringMap = {};
  protected incident = '';
  protected justification = '';
  protected skip = 0;
  protected readonly pageSize = 50;
  protected readonly QueryKind = QueryKind;
  protected readonly QueryParameterType = QueryParameterType;
  protected canChange = computed(() => !this.state.selected()?.isWriteDisabled);

  constructor() {
    effect(() => {
      const id = this.state.selectedId();
      untracked(() => {
        this.queries.set([]);
        this.selected.set(null);
        this.result.set(null);
        this.history.set([]);
        if (id) this.loadCatalog();
      });
    });
  }

  loadCatalog(): void {
    const id = this.state.selectedId();
    if (!id) return;
    this.api.getCatalog(id, this.filter).subscribe(r => {
      if (this.state.selectedId() === id) this.queries.set(r.items);
    });
  }

  choose(q: CatalogQuery): void {
    this.selected.set(q);
    this.result.set(null);
    this.params = {};
    q.parameters.forEach(p => (this.params[p.name] = p.defaultValue ?? null));
    this.loadHistory();
  }

  protected allowed(p: QueryParameter): string[] {
    return p.allowedValues ? p.allowedValues.split('|').map(v => v.trim()).filter(v => v) : [];
  }

  protected inputType(p: QueryParameter): string {
    switch (p.dataType) {
      case QueryParameterType.Int32:
      case QueryParameterType.Int64:
      case QueryParameterType.Decimal:
        return 'number';
      case QueryParameterType.Date:
        return 'date';
      case QueryParameterType.DateTime:
        return 'datetime-local';
      default:
        return 'text';
    }
  }

  private input(skip: number) {
    const parameters: StringMap = {};
    Object.entries(this.params).forEach(([k, v]) => (parameters[k] = v === null || v === undefined || v === '' ? null : String(v)));
    return { parameters, skipCount: skip, maxResultCount: this.pageSize };
  }

  run(skip: number): void {
    const id = this.state.selectedId();
    const q = this.selected();
    if (!id || !q || q.kind !== QueryKind.ReadOnly) return;
    this.skip = skip;
    this.busy.set(true);
    this.api
      .executeQuery(id, q.id, this.input(skip))
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(r => {
        this.result.set(r);
        this.loadHistory();
      });
  }

  protected pageChange = (skip: number) => this.run(skip);

  export(): void {
    const id = this.state.selectedId();
    const q = this.selected();
    if (!id || !q) return;
    this.busy.set(true);
    this.api
      .exportQuery(id, q.id, this.input(0))
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(blob => {
        downloadBlob(blob, `${q.code}-${new Date().toISOString().slice(0, 19).replace(/[:T]/g, '')}.csv`);
        this.loadHistory();
      });
  }

  prepareChange(): void {
    const id = this.state.selectedId();
    const q = this.selected();
    if (!id || !q) return;
    this.busy.set(true);
    this.api
      .prepareQueryExecution(id, { queryId: q.id, parameters: this.input(0).parameters, incidentReference: this.incident.trim(), justification: this.justification.trim() })
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(p => {
        this.preview.set(p);
        this.reviewOpen.set(true);
      });
  }

  private loadHistory(): void {
    const id = this.state.selectedId();
    const q = this.selected();
    if (!id || !q) return;
    this.api.getExecutions(id, { queryId: q.id, onlyMine: true, maxResultCount: 10 }).subscribe(r => this.history.set(r.items));
  }

  protected status = (s: QueryExecutionStatus) => enumName(QueryExecutionStatus, s);
}
