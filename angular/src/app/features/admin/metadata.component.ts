import { PermissionDirective } from '@abp/ng.core';
import { Confirmation, ConfirmationService, ToasterService } from '@abp/ng.theme.shared';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { filter, finalize } from 'rxjs';
import { DatabaseObjectType, RiskLevel, TableOperations, enumOptions } from '../../core/enums';
import {
  AuthorizedSchema, AuthorizedTable, DatabaseContext, DiscoveredObject, UpdateAuthorizedColumn, UpdateAuthorizedTable,
} from '../../core/models';
import { ContextStateService } from '../../core/context-state.service';
import { SupportalApiService } from '../../core/supportal-api.service';

const COLUMN_FLAGS: { key: keyof UpdateAuthorizedColumn; label: string; title: string }[] = [
  { key: 'isVisible', label: 'Visible', title: 'Returned to users at all. Hidden columns never leave the server.' },
  { key: 'isDisplayColumn', label: 'Grid', title: 'Shown in the explorer grid' },
  { key: 'isEditable', label: 'Edit', title: 'Users with the update grant may change it' },
  { key: 'isProtected', label: 'Protect', title: 'Never editable, whatever the other flags say' },
  { key: 'isSensitive', label: 'Sensitive', title: 'Masked unless the user has the sensitive data grant and permission; masked in audit' },
  { key: 'isSearchable', label: 'Search', title: 'Included in free-text search' },
  { key: 'isFilterable', label: 'Filter', title: 'Can be used in filters' },
  { key: 'isSortable', label: 'Sort', title: 'Can be sorted' },
  { key: 'isRequired', label: 'Required', title: 'Must have a value on create and update' },
  { key: 'isConcurrencyToken', label: 'Concurrency', title: 'Checked for concurrent changes even if not edited' },
];

/**
 * Metadata administration: discover what exists in a target database, import tables into the allowlist and decide,
 * column by column, what users may see and change. Imported objects start disabled with every column hidden.
 */
@Component({
  selector: 'sup-metadata',
  imports: [FormsModule, PermissionDirective],
  template: `
    <div class="d-flex flex-wrap align-items-end gap-2 mb-3">
      <h2 class="me-auto mb-0">Tables and columns</h2>
      <select class="form-select w-auto" [ngModel]="contextId()" (ngModelChange)="selectContext($event)" aria-label="Database context">
        <option [ngValue]="null">Choose a database context</option>
        @for (c of contexts(); track c.id) { <option [ngValue]="c.id">{{ c.code }} · {{ c.name }}</option> }
      </select>
    </div>

    @if (contextId()) {
      <div class="row g-3">
        <div class="col-lg-4">
          <div class="card">
            <div class="card-header">Schemas</div>
            <div class="card-body p-0">
              <table class="table table-sm mb-0">
                @for (s of schemas(); track s.id) {
                  <tr>
                    <td>{{ s.schemaName }}</td>
                    <td class="text-end">
                      <div class="form-check form-switch d-inline-block">
                        <input class="form-check-input" type="checkbox" [id]="'s-' + s.id" [checked]="s.isEnabled" (change)="toggleSchema(s)" />
                        <label class="form-check-label small" [for]="'s-' + s.id">{{ s.isEnabled ? 'enabled' : 'disabled' }}</label>
                      </div>
                    </td>
                  </tr>
                } @empty { <tr><td class="text-muted p-2 small">Import a table to add its schema.</td></tr> }
              </table>
            </div>
          </div>

          <div class="card">
            <div class="card-header d-flex align-items-center">
              <span class="me-auto">Authorized tables</span>
            </div>
            <div class="list-group list-group-flush">
              @for (t of tables(); track t.id) {
                <button type="button" class="list-group-item list-group-item-action d-flex justify-content-between" [class.active]="t.id === table()?.id" (click)="openTable(t)">
                  <span>{{ t.schemaName }}.{{ t.tableName }}</span>
                  @if (!t.isEnabled) { <span class="badge bg-secondary">disabled</span> }
                </button>
              } @empty { <div class="list-group-item text-muted small">Nothing imported yet.</div> }
            </div>
          </div>

          <div class="card" *abpPermission="'Supportal.Metadata.Discover'">
            <div class="card-header d-flex align-items-center gap-2">
              <span class="me-auto">Discover</span>
              <button type="button" class="btn btn-sm btn-outline-primary" (click)="discover()" [disabled]="busy()">Scan database</button>
            </div>
            @if (discovered().length) {
              <div class="card-body p-2">
                <select class="form-select form-select-sm mb-2" [(ngModel)]="discoverSchema" (change)="discoverObjects()" aria-label="Schema">
                  @for (s of discoveredSchemas(); track s) { <option [ngValue]="s">{{ s }}</option> }
                </select>
                <input class="form-control form-control-sm mb-2" placeholder="Filter" [(ngModel)]="discoverFilter" aria-label="Filter objects" />
              </div>
              <div class="list-group list-group-flush" style="max-height: 24rem; overflow: auto">
                @for (o of filteredDiscovered(); track o.schemaName + o.name) {
                  <div class="list-group-item d-flex justify-content-between align-items-center py-1">
                    <span class="small">{{ o.name }} @if (o.objectType === DatabaseObjectType.View) { <span class="badge bg-light text-dark">view</span> }</span>
                    @if (o.authorizedTableId) {
                      <span class="small text-success">imported</span>
                    } @else {
                      <button type="button" class="btn btn-sm btn-link py-0" (click)="importObject(o)">Import</button>
                    }
                  </div>
                }
              </div>
            }
          </div>
        </div>

        <div class="col-lg-8">
          @if (table(); as t) {
            <form class="card" #tf="ngForm" (ngSubmit)="saveTable()">
              <div class="card-header d-flex align-items-center gap-2">
                <strong class="me-auto">{{ t.schemaName }}.{{ t.tableName }}</strong>
                <button type="button" class="btn btn-sm btn-outline-secondary" (click)="refresh(t)" title="Re-read columns from the database">Refresh columns</button>
                <button type="button" class="btn btn-sm btn-outline-danger" (click)="removeTable(t)">Remove</button>
              </div>
              <div class="card-body">
                <div class="row g-2">
                  <div class="col-md-5"><label class="form-label small" for="dn">Display name</label>
                    <input id="dn" name="dn" class="form-control form-control-sm" required [(ngModel)]="tableForm.displayName" /></div>
                  <div class="col-md-3"><label class="form-label small" for="risk">Risk</label>
                    <select id="risk" name="risk" class="form-select form-select-sm" [(ngModel)]="tableForm.riskLevel">
                      @for (r of risks; track r.value) { <option [ngValue]="r.value">{{ r.name }}</option> }
                    </select></div>
                  <div class="col-md-2"><label class="form-label small" for="mr">Max rows</label>
                    <input id="mr" name="mr" type="number" min="1" class="form-control form-control-sm" [(ngModel)]="tableForm.maxResultCount" /></div>
                  <div class="col-md-2"><label class="form-label small" for="ma">Max affected</label>
                    <input id="ma" name="ma" type="number" min="1" class="form-control form-control-sm" [(ngModel)]="tableForm.maxAffectedRecords" /></div>
                  <div class="col-md-12 d-flex flex-wrap gap-3 small">
                    <div class="form-check form-switch"><input class="form-check-input" type="checkbox" id="en" name="en" [(ngModel)]="tableForm.isEnabled" />
                      <label class="form-check-label" for="en">Enabled</label></div>
                    @for (o of operationFlags; track o.value) {
                      <div class="form-check"><input class="form-check-input" type="checkbox" [id]="'top' + o.value" [name]="'top' + o.value"
                        [disabled]="t.objectType === DatabaseObjectType.View && o.value !== TableOperations.View"
                        [ngModel]="hasOp(tableForm.allowedOperations, o.value)" (ngModelChange)="toggleOp(o.value, $event)" />
                        <label class="form-check-label" [for]="'top' + o.value">{{ o.name }}</label></div>
                    }
                    <div class="form-check"><input class="form-check-input" type="checkbox" id="aa" name="aa" [(ngModel)]="tableForm.alwaysRequireApproval" />
                      <label class="form-check-label" for="aa">Always require approval</label></div>
                  </div>
                  <div class="col-md-6"><label class="form-label small" for="ds">Default sort</label>
                    <select id="ds" name="ds" class="form-select form-select-sm" [(ngModel)]="tableForm.defaultSortColumn">
                      <option [ngValue]="null"></option>
                      @for (c of t.columns; track c.id) { <option [ngValue]="c.columnName">{{ c.columnName }}</option> }
                    </select></div>
                  <div class="col-md-6"><label class="form-label small" for="desc">Description</label>
                    <input id="desc" name="desc" class="form-control form-control-sm" [(ngModel)]="tableForm.description" /></div>
                </div>

                @if (!hasKey()) {
                  <div class="alert alert-warning small mt-3 mb-0">
                    No primary key was found. Pick the key column(s) below, otherwise only viewing is possible.
                  </div>
                }

                <div class="table-responsive mt-3">
                  <table class="table table-sm align-middle">
                    <thead>
                      <tr>
                        <th>Column</th><th>Type</th><th title="Key">Key</th>
                        @for (f of columnFlags; track f.key) { <th class="text-center small" [title]="f.title">{{ f.label }}</th> }
                        <th>Display name</th><th>Validation (regex)</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (c of columns; track c.columnName; let i = $index) {
                        <tr [class.table-secondary]="!c.isVisible">
                          <td class="text-nowrap">{{ c.columnName }}</td>
                          <td class="small text-muted text-nowrap">{{ typeOf(c.columnName) }}</td>
                          <td class="text-center"><input class="form-check-input" type="checkbox" [name]="'pk' + i" [(ngModel)]="keys[c.columnName]" [attr.aria-label]="'Key ' + c.columnName" /></td>
                          @for (f of columnFlags; track f.key) {
                            <td class="text-center"><input class="form-check-input" type="checkbox" [name]="f.key + i" [(ngModel)]="$any(c)[f.key]" [attr.aria-label]="f.label + ' ' + c.columnName" /></td>
                          }
                          <td><input class="form-control form-control-sm" [name]="'dn' + i" [(ngModel)]="c.displayName" /></td>
                          <td><input class="form-control form-control-sm font-monospace" [name]="'re' + i" [(ngModel)]="c.validationRegex" /></td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              </div>
              <div class="card-footer text-end">
                <button type="submit" class="btn btn-primary" [disabled]="tf.invalid || busy()">Save table and columns</button>
              </div>
            </form>
          } @else {
            <div class="text-muted p-4">Choose an authorized table, or discover and import one.</div>
          }
        </div>
      </div>
    }
  `,
})
export class MetadataComponent implements OnInit {
  private api = inject(SupportalApiService);
  private contextState = inject(ContextStateService);
  private toaster = inject(ToasterService);
  private confirmation = inject(ConfirmationService);

  protected contexts = signal<DatabaseContext[]>([]);
  protected contextId = signal<string | null>(null);
  protected schemas = signal<AuthorizedSchema[]>([]);
  protected tables = signal<AuthorizedTable[]>([]);
  protected table = signal<AuthorizedTable | null>(null);
  protected discoveredSchemas = signal<string[]>([]);
  protected discovered = signal<DiscoveredObject[]>([]);
  protected busy = signal(false);
  protected discoverSchema: string | null = null;
  protected discoverFilter = '';
  protected tableForm!: UpdateAuthorizedTable;
  protected columns: UpdateAuthorizedColumn[] = [];
  protected keys: Record<string, boolean> = {};

  protected readonly DatabaseObjectType = DatabaseObjectType;
  protected readonly TableOperations = TableOperations;
  protected columnFlags = COLUMN_FLAGS;
  protected risks = enumOptions(RiskLevel);
  protected operationFlags = enumOptions(TableOperations).filter(o => o.value !== 0 && o.value !== TableOperations.All);
  protected hasKey = computed(() => this.table()?.columns.some(c => c.isPrimaryKey) ?? false);

  ngOnInit(): void {
    this.api.getContexts({ maxResultCount: 1000 }).subscribe(r => {
      this.contexts.set(r.items);
      // Start on the database selected in the toolbar, if any.
      const selected = this.contextState.selectedId();
      if (selected && r.items.some(c => c.id === selected)) this.selectContext(selected);
    });
  }

  selectContext(id: string | null): void {
    this.contextId.set(id);
    this.table.set(null);
    this.discovered.set([]);
    this.discoveredSchemas.set([]);
    if (id) this.reload();
  }

  private reload(): void {
    const id = this.contextId();
    if (!id) return;
    this.api.getSchemas(id).subscribe(r => this.schemas.set(r.items));
    this.api.getTables(id).subscribe(r => this.tables.set(r.items));
  }

  toggleSchema(s: AuthorizedSchema): void {
    this.api.updateSchema(this.contextId()!, s.id, { description: s.description, isEnabled: !s.isEnabled }).subscribe(() => this.reload());
  }

  discover(): void {
    this.busy.set(true);
    this.api
      .discoverSchemas(this.contextId()!)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(r => {
        this.discoveredSchemas.set(r.items);
        this.discoverSchema = r.items[0] ?? null;
        this.discoverObjects();
      });
  }

  discoverObjects(): void {
    this.api.discoverObjects(this.contextId()!, this.discoverSchema ?? undefined).subscribe(r => this.discovered.set(r.items));
  }

  protected filteredDiscovered(): DiscoveredObject[] {
    const f = this.discoverFilter.trim().toLowerCase();
    return f ? this.discovered().filter(o => o.name.toLowerCase().includes(f)) : this.discovered();
  }

  importObject(o: DiscoveredObject): void {
    this.api.importTable(this.contextId()!, o.schemaName, o.name).subscribe(t => {
      this.toaster.success(`${o.name} imported. It is disabled and all columns are hidden until you configure it.`);
      this.reload();
      this.discoverObjects();
      this.openTable(t);
    });
  }

  openTable(t: AuthorizedTable): void {
    this.api.getTable(this.contextId()!, t.id).subscribe(full => {
      this.table.set(full);
      this.tableForm = {
        displayName: full.displayName, description: full.description, isEnabled: full.isEnabled, allowedOperations: full.allowedOperations,
        riskLevel: full.riskLevel, maxResultCount: full.maxResultCount, maxAffectedRecords: full.maxAffectedRecords,
        alwaysRequireApproval: full.alwaysRequireApproval, defaultSortColumn: full.defaultSortColumn ?? null, concurrencyStamp: full.concurrencyStamp,
      };
      this.columns = [...full.columns]
        .sort((a, b) => a.ordinal - b.ordinal)
        .map(c => ({
          columnName: c.columnName, displayName: c.displayName, isVisible: c.isVisible, isDisplayColumn: c.isDisplayColumn,
          isEditable: c.isEditable, isProtected: c.isProtected, isSensitive: c.isSensitive, isSearchable: c.isSearchable,
          isFilterable: c.isFilterable, isSortable: c.isSortable, isRequired: c.isRequired, isConcurrencyToken: c.isConcurrencyToken,
          validationRegex: c.validationRegex,
        }));
      this.keys = Object.fromEntries(full.columns.map(c => [c.columnName, c.isPrimaryKey]));
    });
  }

  protected typeOf(name: string): string {
    const c = this.table()?.columns.find(x => x.columnName === name);
    return c ? `${c.dataType}${c.maxLength ? '(' + c.maxLength + ')' : ''}${c.isNullable ? '' : ' not null'}` : '';
  }

  protected hasOp = (ops: number, flag: number) => (ops & flag) !== 0;

  toggleOp(flag: number, on: boolean): void {
    this.tableForm.allowedOperations = on ? this.tableForm.allowedOperations | flag : this.tableForm.allowedOperations & ~flag;
  }

  saveTable(): void {
    const t = this.table();
    if (!t) return;
    const contextId = this.contextId()!;
    const primaryKeyColumns = Object.entries(this.keys).filter(([, v]) => v).map(([k]) => k);
    this.busy.set(true);
    // Columns first (so a key column is known to be visible), then the table settings.
    this.api.updateColumns(contextId, t.id, this.columns).subscribe({
      next: () =>
        this.api
          .updateTable(contextId, t.id, { ...this.tableForm, primaryKeyColumns: primaryKeyColumns.length ? primaryKeyColumns : null })
          .pipe(finalize(() => this.busy.set(false)))
          .subscribe(updated => {
            this.toaster.success('Saved.');
            this.reload();
            this.openTable(updated);
          }),
      error: () => this.busy.set(false),
    });
  }

  refresh(t: AuthorizedTable): void {
    this.api.refreshTable(this.contextId()!, t.id).subscribe(updated => {
      this.toaster.success('Columns re-read. New columns start hidden.');
      this.openTable(updated);
    });
  }

  removeTable(t: AuthorizedTable): void {
    this.confirmation
      .warn(`Remove ${t.schemaName}.${t.tableName} from the allowlist? Users lose access immediately.`, 'Remove table')
      .pipe(filter(s => s === Confirmation.Status.confirm))
      .subscribe(() =>
        this.api.deleteTable(this.contextId()!, t.id).subscribe(() => {
          this.table.set(null);
          this.reload();
        }),
      );
  }
}
