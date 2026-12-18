import { ConfigStateService, PermissionService } from '@abp/ng.core';
import { Injectable, computed, inject, signal } from '@angular/core';
import { finalize } from 'rxjs';
import { SelectableDatabaseContext } from './models';
import { Permissions } from './enums';
import { SupportalApiService } from './supportal-api.service';

const STORAGE_KEY = 'supportal.selectedContextId';

/**
 * Holds the database context the user is working in. The selection is per browser tab (sessionStorage),
 * is re-validated against the server on load, and every screen resets its own state when it changes.
 * The server never trusts this value: each request carries the context id and is authorized again.
 */
@Injectable({ providedIn: 'root' })
export class ContextStateService {
  private api = inject(SupportalApiService);
  private config = inject(ConfigStateService);
  private permissions = inject(PermissionService);

  readonly available = signal<SelectableDatabaseContext[]>([]);
  readonly selected = signal<SelectableDatabaseContext | null>(null);
  readonly loading = signal(false);
  readonly loaded = signal(false);

  readonly selectedId = computed(() => this.selected()?.id ?? null);
  readonly isProduction = computed(() => this.selected()?.isProduction ?? false);

  constructor() {
    this.config.getOne$('currentUser').subscribe(user => {
      if (user?.isAuthenticated && this.permissions.getGrantedPolicy(Permissions.ContextsSelect)) {
        this.refresh();
      } else {
        this.available.set([]);
        this.selected.set(null);
        this.loaded.set(false);
      }
    });
  }

  refresh(): void {
    this.loading.set(true);
    this.api
      .getAvailableContexts()
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe(result => {
        this.available.set(result.items);
        this.loaded.set(true);
        const remembered = sessionStorage.getItem(STORAGE_KEY);
        const current = this.selected()?.id ?? remembered;
        const match = result.items.find(c => c.id === current);
        if (match) {
          // Re-select through the server so the selection is audited and the grants are fresh.
          this.select(match.id, true);
        } else {
          this.clear();
        }
      });
  }

  select(id: string, silent = false): void {
    if (!silent && id === this.selectedId()) {
      return;
    }
    this.api.selectContext(id).subscribe({
      next: context => {
        sessionStorage.setItem(STORAGE_KEY, context.id);
        this.selected.set(context);
      },
      error: () => this.clear(),
    });
  }

  clear(): void {
    sessionStorage.removeItem(STORAGE_KEY);
    this.selected.set(null);
  }
}
