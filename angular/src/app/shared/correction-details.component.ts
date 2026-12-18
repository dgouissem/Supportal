import { Component, computed, input } from '@angular/core';
import { CorrectionRequest } from '../core/models';
import { prettyJson } from './ui';

/** Before/after table for a correction request, or the query parameters for a query-based correction. */
@Component({
  selector: 'sup-correction-details',
  template: `
    @let r = request();
    @if (r.recordKeyJson) {
      <div class="small mb-2"><span class="text-muted">Record key</span> <code>{{ r.recordKeyJson }}</code></div>
    }
    @if (r.details.length) {
      <div class="table-responsive">
        <table class="table table-sm table-bordered align-middle mb-0">
          <thead class="table-light">
            <tr><th>Column</th><th>Before</th><th>After</th></tr>
          </thead>
          <tbody>
            @for (d of r.details; track d.columnName) {
              <tr [class.table-warning]="d.oldValue !== d.newValue">
                <td>
                  {{ d.columnName }}
                  @if (d.isSensitive) { <i class="fa fa-lock text-muted ms-1" title="Sensitive"></i> }
                </td>
                <td class="font-monospace">{{ d.oldValue ?? '∅' }}</td>
                <td class="font-monospace">{{ d.newValue ?? '∅' }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    }
    @if (r.queryParametersJson) {
      <div class="small text-muted">Query parameters (version {{ r.queryVersionNumber }})</div>
      <pre class="bg-light p-2 small mb-0">{{ params() }}</pre>
    }
    <div class="small mt-2"><span class="text-muted">Justification</span> {{ r.justification }}</div>
  `,
})
export class CorrectionDetailsComponent {
  readonly request = input.required<CorrectionRequest>();
  protected params = computed(() => prettyJson(this.request().queryParametersJson));
}
