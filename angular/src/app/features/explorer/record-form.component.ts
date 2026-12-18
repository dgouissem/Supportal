import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { ContextStateService } from '../../core/context-state.service';
import { ColumnDataKind, CorrectionOperationType } from '../../core/enums';
import { CorrectionPreview, ExplorerColumn, ExplorerTableMetadata, RecordDto, StringMap } from '../../core/models';
import { SupportalApiService } from '../../core/supportal-api.service';

interface Field {
  column: ExplorerColumn;
  value: string | null;
  original: string | null;
  isNull: boolean;
  editable: boolean;
}

/**
 * Builds a form from column metadata. Only editable (or settable-on-create) columns get inputs; values are sent as
 * strings and validated again on the server. Step one of a change: it produces a preview, it never writes.
 */
@Component({
  selector: 'sup-record-form',
  imports: [FormsModule],
  template: `
    <form #f="ngForm" (ngSubmit)="prepare()">
      @if (mode() === 'delete') {
        <div class="alert alert-danger py-2">You are about to delete this record. Review it below.</div>
      }
      <div class="row g-2">
        @for (field of fields(); track field.column.name) {
          <div class="col-md-6">
            <label class="form-label small mb-0" [for]="'f-' + field.column.name">
              {{ field.column.displayName }}
              @if (field.column.isPrimaryKey) { <i class="fa fa-key text-muted" title="Key"></i> }
              @if (field.column.isSensitive) { <i class="fa fa-lock text-muted" title="Sensitive"></i> }
              @if (field.column.isRequired && field.editable) { <span class="text-danger">*</span> }
              <span class="text-muted">({{ field.column.dataType }})</span>
            </label>
            @if (field.editable) {
              <div class="input-group input-group-sm">
                @if (field.column.dataKind === ColumnDataKind.Boolean) {
                  <select class="form-select" [id]="'f-' + field.column.name" [name]="field.column.name" [(ngModel)]="field.value" [disabled]="field.isNull">
                    <option value="true">true</option><option value="false">false</option>
                  </select>
                } @else {
                  <input class="form-control" [id]="'f-' + field.column.name" [name]="field.column.name" [(ngModel)]="field.value"
                    [type]="inputType(field.column)" [attr.maxlength]="field.column.maxLength ?? null"
                    [pattern]="field.column.validationRegex ?? ''" [required]="field.column.isRequired" [disabled]="field.isNull" />
                }
                @if (field.column.isNullable && !field.column.isRequired) {
                  <span class="input-group-text">
                    <input class="form-check-input mt-0 me-1" type="checkbox" [id]="'n-' + field.column.name" [name]="'null-' + field.column.name"
                      [(ngModel)]="field.isNull" /><label class="small" [for]="'n-' + field.column.name">null</label>
                  </span>
                }
              </div>
            } @else {
              <div class="form-control form-control-sm bg-light text-truncate" [id]="'f-' + field.column.name">{{ field.original ?? 'null' }}</div>
            }
          </div>
        }
      </div>

      @if (mode() !== 'view') {
        <hr />
        <div class="row g-2">
          <div class="col-md-4">
            <label class="form-label small mb-0" for="incident">Incident or ticket <span class="text-danger">*</span></label>
            <input class="form-control form-control-sm" id="incident" name="incident" required maxlength="64" [(ngModel)]="incident" placeholder="INC-12345" />
          </div>
          <div class="col-md-8">
            <label class="form-label small mb-0" for="justification">Why is this change needed? <span class="text-danger">*</span></label>
            <input class="form-control form-control-sm" id="justification" name="justification" required maxlength="2000" [(ngModel)]="justification" />
          </div>
        </div>
      }

      <div class="d-flex justify-content-end gap-2 mt-3">
        <button type="button" class="btn btn-outline-secondary" (click)="cancelled.emit()">{{ mode() === 'view' ? 'Close' : 'Cancel' }}</button>
        @if (mode() !== 'view') {
          <button type="submit" class="btn" [class.btn-danger]="mode() === 'delete'" [class.btn-primary]="mode() !== 'delete'"
            [disabled]="f.invalid || busy() || (mode() === 'edit' && !hasChanges())">
            Review {{ mode() === 'delete' ? 'deletion' : 'change' }}
          </button>
        }
      </div>
    </form>
  `,
})
export class RecordFormComponent implements OnInit {
  private api = inject(SupportalApiService);
  private state = inject(ContextStateService);

  readonly table = input.required<ExplorerTableMetadata>();
  readonly mode = input.required<'view' | 'edit' | 'create' | 'delete'>();
  readonly record = input<RecordDto | null>(null);
  readonly prepared = output<CorrectionPreview>();
  readonly cancelled = output<void>();

  protected fields = signal<Field[]>([]);
  protected busy = signal(false);
  protected incident = '';
  protected justification = '';
  protected readonly ColumnDataKind = ColumnDataKind;

  // A method, not a computed: field values are edited in place by ngModel.
  protected hasChanges(): boolean {
    return this.fields().some(f => f.editable && this.current(f) !== f.original);
  }

  ngOnInit(): void {
    const values = this.record()?.values ?? {};
    const mode = this.mode();
    this.fields.set(
      this.table()
        .columns.filter(c => mode !== 'create' || c.canSetOnCreate || c.isPrimaryKey)
        .map(c => {
          const original = values[c.name] ?? null;
          const editable = !c.isMasked && ((mode === 'edit' && c.canUpdate) || (mode === 'create' && c.canSetOnCreate));
          return { column: c, value: mode === 'create' ? null : original, original, isNull: mode !== 'create' && original === null && editable, editable };
        })
        .filter(f => mode !== 'create' || f.editable),
    );
  }

  protected inputType(c: ExplorerColumn): string {
    switch (c.dataKind) {
      case ColumnDataKind.Int16:
      case ColumnDataKind.Int32:
      case ColumnDataKind.Int64:
      case ColumnDataKind.Decimal:
      case ColumnDataKind.Double:
        return 'number';
      case ColumnDataKind.Date:
        return 'date';
      case ColumnDataKind.DateTime:
        return 'datetime-local';
      default:
        return 'text';
    }
  }

  private current(f: Field): string | null {
    return f.isNull ? null : f.value === undefined || f.value === null ? (f.column.dataKind === ColumnDataKind.String ? '' : null) : String(f.value);
  }

  prepare(): void {
    const contextId = this.state.selectedId();
    if (!contextId) return;
    const mode = this.mode();
    const values: StringMap = {};
    for (const f of this.fields()) {
      if (!f.editable) continue;
      const v = this.current(f);
      if (mode === 'create' ? v !== null && v !== '' : v !== f.original) {
        values[f.column.name] = v;
      }
    }
    const operation = mode === 'create' ? CorrectionOperationType.Create : mode === 'edit' ? CorrectionOperationType.Update : CorrectionOperationType.Delete;
    this.busy.set(true);
    this.api
      .prepareRecordChange(contextId, {
        tableId: this.table().id,
        operation,
        key: mode === 'create' ? null : this.record()?.key,
        values: mode === 'delete' ? null : values,
        incidentReference: this.incident.trim(),
        justification: this.justification.trim(),
      })
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe(p => this.prepared.emit(p));
  }
}
