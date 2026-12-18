import { Component, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { authErrorText } from '../../../core/auth-errors';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { AdminApiService } from '../admin-api.service';
import { AdminScopeStore } from '../admin-scope.store';
import type { AdminScopeValue, AdminUserRow, ComposeTarget, DateRange, Paged, UserStatusFilter } from '../admin.models';
import { ComposeMessageComponent } from '../compose-message/compose-message.component';
import { ScopeBarComponent } from '../scope-bar/scope-bar.component';
import { UsersTableComponent } from './users-table/users-table.component';

const STATUS_CHIPS: readonly { value: UserStatusFilter; label: string }[] = [
  { value: 'all', label: 'الكل' },
  { value: 'active', label: 'نشطين' },
  { value: 'stopped', label: 'وقفوا' },
];

/** «المستخدمين»: the scope bar, the status chips, the users table and the pager. */
@Component({
  imports: [ArDigitsPipe, ComposeMessageComponent, ScopeBarComponent, UsersTableComponent],
  selector: 'app-admin-users',
  styleUrl: './users.component.scss',
  templateUrl: './users.component.html',
})
export class UsersComponent {
  private readonly api = inject(AdminApiService);
  protected readonly store = inject(AdminScopeStore);

  protected readonly chips = STATUS_CHIPS;
  protected readonly q = signal('');
  protected readonly status = signal<UserStatusFilter>('all');

  /** Back to page 1 whenever the scope, the search or the status changes. */
  protected readonly page = linkedSignal({
    source: () => ({ scope: this.store.scope(), q: this.q(), status: this.status() }),
    computation: () => 1,
  });

  protected readonly result = signal<Paged<AdminUserRow> | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly pages = computed(() => {
    const data = this.result();
    return data && data.pageSize > 0 ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;
  });

  protected readonly composeTarget = signal<ComposeTarget | null>(null);

  /** Each request gets a number; only the newest answer is shown, so a slow old answer never overwrites a new one. */
  private requestSeq = 0;

  constructor() {
    effect(() => {
      const scope = this.store.scope();
      const range = this.store.month().range;
      const q = this.q();
      const status = this.status();
      const page = this.page();
      untracked(() => {
        void this.load(scope, status, q, range, page);
      });
    });
  }

  protected onSearch(term: string): void {
    this.q.set(term.trim());
  }

  protected setStatus(value: UserStatusFilter): void {
    this.status.set(value);
  }

  protected go(delta: number): void {
    this.page.update(p => Math.min(Math.max(1, p + delta), this.pages()));
  }

  /** «رسالة للكل»: the target depends on the scope (Appendix A «Compose»). */
  protected messageAll(): void {
    const scope = this.store.scope();
    const groups = this.store.me()?.groups ?? [];
    if (scope === 'none') {
      return;
    }
    if (scope !== 'all') {
      this.composeTarget.set({ kind: 'group', id: scope, name: groups.find(g => g.id === scope)?.name ?? '' });
      return;
    }
    if (this.store.isSuperAdmin()) {
      this.composeTarget.set({ kind: 'all' });
      return;
    }
    this.composeTarget.set({ kind: 'pick-group', groups });
  }

  private async load(
    scope: AdminScopeValue,
    status: UserStatusFilter,
    q: string,
    range: DateRange,
    page: number,
  ): Promise<void> {
    const seq = ++this.requestSeq;
    this.loading.set(true);
    const response = await this.api.users(scope, { q, status, range, page });
    if (seq !== this.requestSeq) {
      return;
    }
    this.loading.set(false);
    if (response.ok) {
      this.result.set(response.value);
      this.error.set(null);
    } else {
      this.result.set(null);
      this.error.set(authErrorText(response.error));
    }
  }
}
