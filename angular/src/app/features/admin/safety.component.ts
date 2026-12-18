import { PermissionDirective } from '@abp/ng.core';
import { Confirmation, ConfirmationService, ToasterService } from '@abp/ng.theme.shared';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { filter } from 'rxjs';
import { CorrectionOperationType, DatabaseEnvironment, DatabaseProviderType, RiskLevel, enumName, enumOptions } from '../../core/enums';
import { CreateUpdateOperationRiskPolicy, DatabaseContext, DatabaseProviderConfiguration, OperationRiskPolicy, SafetySettings } from '../../core/models';
import { SupportalApiService } from '../../core/supportal-api.service';
import { RiskBadgeComponent } from '../../shared/ui';

function newPolicy(): CreateUpdateOperationRiskPolicy {
  return { databaseContextId: null, environment: null, operation: CorrectionOperationType.Update, minimumRiskLevel: RiskLevel.Medium, maxAffectedRecords: null, isEnabled: true, description: null };
}

/** Kill switches, global limits, risk policies and database provider enablement. */
@Component({
  selector: 'sup-safety',
  imports: [FormsModule, PermissionDirective, RiskBadgeComponent],
  template: `
    <h2>Safety and providers</h2>

    @if (settings(); as s) {
      <div class="card" *abpPermission="'Supportal.Configuration.Safety'">
        <div class="card-header">Kill switches and limits</div>
        <div class="card-body">
          <div class="d-flex flex-wrap gap-3 mb-3">
            <button type="button" class="btn" [class.btn-danger]="!s.emergencyReadOnly" [class.btn-outline-danger]="s.emergencyReadOnly" (click)="toggleEmergency(s)">
              <i class="fa fa-ban me-1"></i>{{ s.emergencyReadOnly ? 'Turn off emergency read-only' : 'Emergency read-only' }}
            </button>
            <div class="form-check form-switch align-self-center">
              <input class="form-check-input" type="checkbox" id="we" [(ngModel)]="s.writesEnabled" />
              <label class="form-check-label" for="we">Writes enabled</label>
            </div>
          </div>
          <div class="row g-2">
            <div class="col-md-6"><label class="form-label" for="ir">Incident reference format (regex)</label>
              <input id="ir" class="form-control font-monospace" [(ngModel)]="s.incidentReferenceRegex" /></div>
            <div class="col-md-3"><label class="form-label" for="gm">Global max affected rows</label>
              <input id="gm" type="number" min="1" max="10000" class="form-control" [(ngModel)]="s.globalMaxAffectedRecords" /></div>
          </div>
        </div>
        <div class="card-footer text-end"><button type="button" class="btn btn-primary" (click)="saveSettings(s)">Save</button></div>
      </div>
    }

    <div class="card" *abpPermission="'Supportal.Configuration.RiskPolicies'">
      <div class="card-header">Risk policies <span class="small text-muted">(can only raise risk, never lower it)</span></div>
      <div class="card-body p-0">
        <table class="table table-sm mb-0 align-middle">
          <thead><tr><th>Applies to</th><th>Operation</th><th>Minimum risk</th><th>Max rows</th><th>Enabled</th><th>Description</th><th></th></tr></thead>
          <tbody>
            @for (p of policies(); track p.id) {
              <tr>
                <td>{{ scope(p) }}</td>
                <td>{{ op(p.operation) }}</td>
                <td><sup-risk-badge [level]="p.minimumRiskLevel" /></td>
                <td>{{ p.maxAffectedRecords }}</td>
                <td>{{ p.isEnabled ? 'yes' : 'no' }}</td>
                <td class="small">{{ p.description }}</td>
                <td class="text-end">
                  <button type="button" class="btn btn-sm btn-link" (click)="edit(p)">Edit</button>
                  <button type="button" class="btn btn-sm btn-link text-danger" (click)="removePolicy(p)">Delete</button>
                </td>
              </tr>
            } @empty { <tr><td colspan="7" class="text-muted p-3">No extra policies. Built-in rules still apply.</td></tr> }
          </tbody>
        </table>
      </div>
      <form class="card-footer" (ngSubmit)="savePolicy()">
        <div class="row g-2 align-items-end">
          <div class="col-md-3"><label class="form-label small" for="pc">Database</label>
            <select id="pc" name="pc" class="form-select form-select-sm" [(ngModel)]="policy.databaseContextId">
              <option [ngValue]="null">Any</option>
              @for (c of contexts(); track c.id) { <option [ngValue]="c.id">{{ c.code }}</option> }
            </select></div>
          <div class="col-md-2"><label class="form-label small" for="pe">Environment</label>
            <select id="pe" name="pe" class="form-select form-select-sm" [(ngModel)]="policy.environment">
              <option [ngValue]="null">Any</option>
              @for (e of environments; track e.value) { <option [ngValue]="e.value">{{ e.name }}</option> }
            </select></div>
          <div class="col-md-2"><label class="form-label small" for="po">Operation</label>
            <select id="po" name="po" class="form-select form-select-sm" [(ngModel)]="policy.operation">
              @for (o of operations; track o.value) { <option [ngValue]="o.value">{{ o.name }}</option> }
            </select></div>
          <div class="col-md-2"><label class="form-label small" for="pr">Minimum risk</label>
            <select id="pr" name="pr" class="form-select form-select-sm" [(ngModel)]="policy.minimumRiskLevel">
              @for (r of risks; track r.value) { <option [ngValue]="r.value">{{ r.name }}</option> }
            </select></div>
          <div class="col-md-1"><label class="form-label small" for="pm">Max rows</label>
            <input id="pm" name="pm" type="number" min="1" class="form-control form-control-sm" [(ngModel)]="policy.maxAffectedRecords" /></div>
          <div class="col-md-2"><label class="form-label small" for="pd">Description</label>
            <input id="pd" name="pd" class="form-control form-control-sm" [(ngModel)]="policy.description" /></div>
          <div class="col-12 d-flex gap-2 justify-content-end">
            <div class="form-check me-auto"><input class="form-check-input" type="checkbox" id="pen" name="pen" [(ngModel)]="policy.isEnabled" /><label class="form-check-label small" for="pen">Enabled</label></div>
            @if (editingId) { <button type="button" class="btn btn-sm btn-link" (click)="resetPolicy()">Cancel edit</button> }
            <button type="submit" class="btn btn-sm btn-primary">{{ editingId ? 'Update policy' : 'Add policy' }}</button>
          </div>
        </div>
      </form>
    </div>

    <div class="card" *abpPermission="'Supportal.Configuration.Providers'">
      <div class="card-header">Database providers</div>
      <div class="card-body p-0">
        <table class="table table-sm mb-0 align-middle">
          <thead><tr><th>Provider</th><th>Implemented</th><th>Production-ready adapter</th><th>Security tested</th><th>Enabled</th><th>Notes</th><th></th></tr></thead>
          <tbody>
            @for (p of providers(); track p.id) {
              <tr>
                <td>{{ provider(p.providerType) }}</td>
                <td>{{ p.isImplemented ? 'yes' : 'no' }}</td>
                <td>{{ p.isProductionReady ? 'yes' : 'no' }}</td>
                <td><input class="form-check-input" type="checkbox" [(ngModel)]="p.isSecurityTested" [disabled]="!p.isImplemented" [attr.aria-label]="'Security tested ' + provider(p.providerType)" /></td>
                <td><input class="form-check-input" type="checkbox" [(ngModel)]="p.isEnabled" [disabled]="!p.isImplemented" [attr.aria-label]="'Enabled ' + provider(p.providerType)" /></td>
                <td><input class="form-control form-control-sm" [(ngModel)]="p.notes" [attr.aria-label]="'Notes ' + provider(p.providerType)" /></td>
                <td class="text-end"><button type="button" class="btn btn-sm btn-outline-primary" [disabled]="!p.isImplemented" (click)="saveProvider(p)">Save</button></td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <div class="card-footer small text-muted">
        Production contexts need an adapter that is production-ready and marked security tested. Only SQL Server ships production-ready.
      </div>
    </div>
  `,
})
export class SafetyComponent implements OnInit {
  private api = inject(SupportalApiService);
  private toaster = inject(ToasterService);
  private confirmation = inject(ConfirmationService);

  protected settings = signal<SafetySettings | null>(null);
  protected policies = signal<OperationRiskPolicy[]>([]);
  protected providers = signal<DatabaseProviderConfiguration[]>([]);
  protected contexts = signal<DatabaseContext[]>([]);
  protected policy = newPolicy();
  protected editingId: string | null = null;
  protected environments = enumOptions(DatabaseEnvironment);
  protected operations = enumOptions(CorrectionOperationType);
  protected risks = enumOptions(RiskLevel);

  ngOnInit(): void {
    this.api.getSafety().subscribe({ next: s => this.settings.set(s), error: () => undefined });
    this.loadPolicies();
    this.api.getProviders().subscribe({ next: r => this.providers.set(r.items), error: () => undefined });
    this.api.getContexts({ maxResultCount: 1000 }).subscribe({ next: r => this.contexts.set(r.items), error: () => undefined });
  }

  private loadPolicies(): void {
    this.api.getRiskPolicies().subscribe({ next: r => this.policies.set(r.items), error: () => undefined });
  }

  toggleEmergency(s: SafetySettings): void {
    const turningOn = !s.emergencyReadOnly;
    const apply = () => this.saveSettings({ ...s, emergencyReadOnly: turningOn });
    if (!turningOn) {
      apply();
      return;
    }
    this.confirmation
      .warn('Every write to every database stops immediately, including approved requests. Reads keep working.', 'Turn on emergency read-only?')
      .pipe(filter(st => st === Confirmation.Status.confirm))
      .subscribe(apply);
  }

  saveSettings(s: SafetySettings): void {
    this.api.updateSafety(s).subscribe(saved => {
      this.settings.set(saved);
      this.toaster.success('Safety settings saved.');
    });
  }

  edit(p: OperationRiskPolicy): void {
    const { id, ...rest } = p;
    this.editingId = id;
    this.policy = { ...rest };
  }

  resetPolicy(): void {
    this.editingId = null;
    this.policy = newPolicy();
  }

  savePolicy(): void {
    const call = this.editingId ? this.api.updateRiskPolicy(this.editingId, this.policy) : this.api.createRiskPolicy(this.policy);
    call.subscribe(() => {
      this.resetPolicy();
      this.loadPolicies();
    });
  }

  removePolicy(p: OperationRiskPolicy): void {
    this.confirmation
      .warn('Delete this risk policy?', 'Delete policy')
      .pipe(filter(st => st === Confirmation.Status.confirm))
      .subscribe(() => this.api.deleteRiskPolicy(p.id).subscribe(() => this.loadPolicies()));
  }

  saveProvider(p: DatabaseProviderConfiguration): void {
    this.api.updateProvider(p.providerType, { isEnabled: p.isEnabled, isSecurityTested: p.isSecurityTested, notes: p.notes }).subscribe(() =>
      this.toaster.success('Provider saved.'),
    );
  }

  protected scope(p: OperationRiskPolicy): string {
    const ctx = p.databaseContextId ? this.contexts().find(c => c.id === p.databaseContextId)?.code ?? 'one database' : 'any database';
    const env = p.environment !== null && p.environment !== undefined ? enumName(DatabaseEnvironment, p.environment) : 'any environment';
    return `${ctx}, ${env}`;
  }

  protected op = (o: CorrectionOperationType) => enumName(CorrectionOperationType, o);
  protected provider = (t: DatabaseProviderType) => enumName(DatabaseProviderType, t);
}
