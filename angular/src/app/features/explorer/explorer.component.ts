import { ModalComponent } from '@abp/ng.theme.shared';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ContextStateService } from '../../core/context-state.service';
import { ColumnDataKind, CorrectionOperationType, FilterOperator, enumOptions } from '../../core/enums';
import {
  CorrectionPreview, CorrectionRequest, ExplorerSchema, ExplorerTableMetadata, GetRecordsInput, RecordDto, RecordFilter,
  RecordPage, StringMap,
} from '../../core/models';
import { SupportalApiService } from '../../core/supportal-api.service';
import { ContextBannerComponent } from '../../shared/context-banner.component';
import { CorrectionReviewComponent } from '../../shared/correction-review.component';
import { PagerComponent, RiskBadgeComponent } from '../../shared/ui';
import { RecordFormComponent } from './record-form.component';

type EditorMode = { kind: 'view' | 'edit' | 'create' | 'delete'; record?: RecordDto };

/**
 * Dynamic data explorer. Everything on screen comes from the table's allowlisted metadata: hidden columns are never
 * returned by the server, sensitive ones arrive masked, and edit, create and delete buttons only appear where the
 * user's context grant and the table configuration both allow it.
 */
@Component({
  selector: 'sup-explorer',
  imports: [FormsModule, ContextBannerComponent, PagerComponent, RiskBadgeComponent, ModalComponent, RecordFormComponent, CorrectionReviewComponent],
  template: `
    <h2>Data explorer</h2>
    <sup-context-banner title="Browse authorized tables">
      <div class="row g-3">
        <div class="col-lg-3">
          <div class="card">
            <div class="card-body p-2">
              <input class="form-control form-control-sm mb-2" placeholder="Find a table" [(ngModel)]="tableFilter" aria-label="Find a table" />
              @for (s of filteredNavigation(); track s.schemaName) {
                <div class="small text-uppercase text-muted mt-2 px-1">{{ s.schemaName }}</div>
                <div class="list-group list-group-flush">
                  @for (t of s.tables; track t.id) {
                    <button type="button" class="list-group-item list-group-item-action py-1 px-2 d-flex justify-content-between"
                      [class.active]="t.id === table()?.id" (click)="openTable(t.id)">
                      <span>{{ t.displayName }} @if (t.objectType === 1) { <span class="badge bg-light text-dark">view</span> }</span>
                    </button>
                  }
                </div>
              } @empty {
                <div class="text-muted small p-2">No tables are authorized for you in this database.</div>
              }
            </div>
          </div>
        </div>

        <div class="col-lg-9">
          @if (table(); as t) {
            <div class="card">
              <div class="card-header d-flex flex-wrap align-items-center gap-2">
                <strong class="me-1">{{ t.displayName }}</strong>
                <code class="small">{{ t.schemaName }}.{{ t.tableName }}</code>
                <sup-risk-badge [level]="t.riskLevel" />
                <span class="ms-auto"></span>
                @if (t.canCreate && canWrite()) {
                  <button type="button" class="btn btn-sm btn-primary" (click)="openEditor({ kind: 'create' })"><i class="fa fa-plus me-1"></i>New record</button>
                }
              </div>
              <div class="card-body">
                <form class="row g-2 mb-2" (ngSubmit)="search(0)">
                  <div class="col-md-5">
                    <input class="form-control form-control-sm" name="search" placeholder="Search searchable columns" [(ngModel)]="query.search" aria-label="Search" />
                  </div>
                  <div class="col-auto"><button class="btn btn-sm btn-outline-primary" type="submit">Search</button></div>
                  <div class="col-auto"><button class="btn btn-sm btn-link" type="button" (click)="addFilter()">Add filter</button></div>
                </form>
                @for (f of query.filters; track $index) {
                  <div class="row g-2 mb-2 align-items-center">
                    <div class="col-md-4">
                      <select class="form-select form-select-sm" [(ngModel)]="f.column" aria-label="Filter column">
                        @for (c of filterableColumns(); track c.name) { <option [ngValue]="c.name">{{ c.displayName }}</option> }
                      </select>
                    </div>
                    <div class="col-md-3">
                      <select class="form-select form-select-sm" [(ngModel)]="f.operator" aria-label="Operator">
                        @for (o of operators; track o.value) { <option [ngValue]="o.value">{{ o.name }}</option> }
                      </select>
                    </div>
                    <div class="col-md-4">
                      @if (f.operator !== 8 && f.operator !== 9) {
                        <input class="form-control form-control-sm" [(ngModel)]="f.value" aria-label="Filter value" />
                      }
                    </div>
                    <div class="col-md-1"><button type="button" class="btn btn-sm btn-link text-danger" (click)="query.filters.splice($index, 1)" aria-label="Remove filter"><i class="fa fa-times"></i></button></div>
                  </div>
                }

                <div class="table-responsive">
                  <table class="table table-sm table-hover align-middle">
                    <thead>
                      <tr>
                        @for (c of gridColumns(); track c.name) {
                          <th class="text-nowrap" [class.sortable]="c.isSortable" (click)="sort(c.name, c.isSortable)">
                            {{ c.displayName }}
                            @if (c.isSensitive) { <i class="fa fa-lock text-muted small" title="Sensitive"></i> }
                            @if (query.sortColumn === c.name) { <i class="fa" [class.fa-sort-down]="query.sortDescending" [class.fa-sort-up]="!query.sortDescending"></i> }
                          </th>
                        }
                        <th></th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (row of page()?.rows ?? []; track $index) {
                        <tr>
                          @for (c of gridColumns(); track c.name) {
                            <td class="text-truncate" style="max-width: 18rem" [class.text-muted]="row[c.name] === null">{{ row[c.name] ?? 'null' }}</td>
                          }
                          <td class="text-end text-nowrap">
                            @if (hasKey()) {
                              <button type="button" class="btn btn-sm btn-link" (click)="openRecord(row, 'view')" title="View"><i class="fa fa-eye"></i></button>
                              @if (t.canUpdate && canWrite()) {
                                <button type="button" class="btn btn-sm btn-link" (click)="openRecord(row, 'edit')" title="Edit"><i class="fa fa-pen"></i></button>
                              }
                              @if (t.canDelete && canWrite()) {
                                <button type="button" class="btn btn-sm btn-link text-danger" (click)="openRecord(row, 'delete')" title="Delete"><i class="fa fa-trash"></i></button>
                              }
                            }
                          </td>
                        </tr>
                      } @empty {
                        <tr><td [attr.colspan]="gridColumns().length + 1" class="text-muted">No records match.</td></tr>
                      }
                    </tbody>
                  </table>
                </div>
                <div class="d-flex align-items-center">
                  <span class="small text-muted me-auto">{{ page()?.elapsedMilliseconds }} ms</span>
                  <sup-pager [total]="page()?.totalCount ?? 0" [skip]="query.skipCount" [pageSize]="query.maxResultCount" [onChange]="pageChange" />
                </div>
              </div>
            </div>
          } @else {
            <div class="text-muted p-4">Choose a table on the left.</div>
          }
        </div>
      </div>
    </sup-context-banner>

    <abp-modal [visible]="editorOpen()" (visibleChange)="editorOpen.set($event)" [options]="{ size: 'lg' }" [suppressUnsavedChangesWarning]="true">
      <ng-template #abpHeader><h5>{{ editorTitle() }}</h5></ng-template>
      <ng-template #abpBody>
        @if (preview(); as p) {
          <sup-correction-review [preview]="p" (done)="afterChange($event)" />
        } @else if (editor(); as e) {
          @if (table(); as t) {
            <sup-record-form [table]="t" [mode]="e.kind" [record]="e.record ?? null" (prepared)="preview.set($event)" (cancelled)="editorOpen.set(false)" />
          }
        }
      </ng-template>
    </abp-modal>
  `,
  styles: [`th.sortable { cursor: pointer; }`],
})
export class ExplorerComponent {
  private api = inject(SupportalApiService);
  protected state = inject(ContextStateService);

  protected navigation = signal<ExplorerSchema[]>([]);
  protected table = signal<ExplorerTableMetadata | null>(null);
  protected page = signal<RecordPage | null>(null);
  protected editor = signal<EditorMode | null>(null);
  protected preview = signal<CorrectionPreview | null>(null);
  protected editorOpen = signal(false);
  protected tableFilter = '';
  protected query: GetRecordsInput = this.emptyQuery();
  protected operators = enumOptions(FilterOperator);

  protected canWrite = computed(() => !this.state.selected()?.isWriteDisabled);
  protected gridColumns = computed(() => this.table()?.columns.filter(c => c.isDisplayColumn || c.isPrimaryKey) ?? []);
  protected filterableColumns = computed(() => this.table()?.columns.filter(c => c.isFilterable) ?? []);
  protected hasKey = computed(() => this.table()?.columns.some(c => c.isPrimaryKey) ?? false);
  protected editorTitle = computed(() => {
    const e = this.editor();
    if (this.preview()) return 'Review the change';
    return e?.kind === 'create' ? 'New record' : e?.kind === 'edit' ? 'Edit record' : e?.kind === 'delete' ? 'Delete record' : 'Record';
  });

  constructor() {
    // Switching context wipes everything that belonged to the previous database.
    effect(() => {
      const id = this.state.selectedId();
      untracked(() => {
        this.table.set(null);
        this.page.set(null);
        this.navigation.set([]);
        this.editorOpen.set(false);
        if (id) {
          this.api.getNavigation(id).subscribe(r => {
            if (this.state.selectedId() === id) this.navigation.set(r.items);
          });
        }
      });
    });
  }

  protected filteredNavigation(): ExplorerSchema[] {
    const f = this.tableFilter.trim().toLowerCase();
    if (!f) return this.navigation();
    return this.navigation()
      .map(s => ({ ...s, tables: s.tables.filter(t => t.displayName.toLowerCase().includes(f) || t.tableName.toLowerCase().includes(f)) }))
      .filter(s => s.tables.length);
  }

  openTable(tableId: string): void {
    const contextId = this.state.selectedId();
    if (!contextId) return;
    this.api.getTableMetadata(contextId, tableId).subscribe(t => {
      this.table.set(t);
      this.query = this.emptyQuery(t.defaultPageSize);
      this.search(0);
    });
  }

  search(skip: number): void {
    const contextId = this.state.selectedId();
    const t = this.table();
    if (!contextId || !t) return;
    this.query.skipCount = skip;
    const input: GetRecordsInput = { ...this.query, filters: this.query.filters.filter(f => f.column) };
    this.api.getRecords(contextId, t.id, input).subscribe(p => this.page.set(p));
  }

  protected pageChange = (skip: number) => this.search(skip);

  sort(column: string, sortable: boolean): void {
    if (!sortable) return;
    this.query.sortDescending = this.query.sortColumn === column ? !this.query.sortDescending : false;
    this.query.sortColumn = column;
    this.search(0);
  }

  addFilter(): void {
    const first = this.filterableColumns()[0];
    if (first) this.query.filters.push({ column: first.name, operator: FilterOperator.Equals, value: '' } as RecordFilter);
  }

  openRecord(row: StringMap, kind: 'view' | 'edit' | 'delete'): void {
    const contextId = this.state.selectedId();
    const t = this.table();
    if (!contextId || !t) return;
    const key: StringMap = {};
    t.columns.filter(c => c.isPrimaryKey).forEach(c => (key[c.name] = row[c.name]));
    this.api.getRecord(contextId, t.id, key).subscribe(record => this.openEditor({ kind, record }));
  }

  openEditor(mode: EditorMode): void {
    this.preview.set(null);
    this.editor.set(mode);
    this.editorOpen.set(true);
  }

  afterChange(result: CorrectionRequest | null): void {
    this.editorOpen.set(false);
    this.preview.set(null);
    if (result) this.search(this.query.skipCount);
  }

  private emptyQuery(pageSize = 25): GetRecordsInput {
    return { search: '', filters: [], sortColumn: null, sortDescending: false, skipCount: 0, maxResultCount: pageSize };
  }

  // Exposed for the template's enum comparisons.
  protected readonly ColumnDataKind = ColumnDataKind;
  protected readonly CorrectionOperationType = CorrectionOperationType;
}
