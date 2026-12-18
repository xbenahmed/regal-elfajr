import { Component, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthError, authErrorText } from '../../../core/auth-errors';
import { HijriService } from '../../../core/hijri.service';
import { currentAndPrevious } from '../../../core/ranking-months';
import { AdminApiService } from '../admin-api.service';
import { AdminScopeStore } from '../admin-scope.store';
import type { AdminRanking, AdminScopeValue, AdminUserRow, ComposeTarget, DateRange, InactiveResponse, Overview } from '../admin.models';
import { ComposeMessageComponent } from '../compose-message/compose-message.component';
import { ScopeBarComponent } from '../scope-bar/scope-bar.component';
import { UsersTableComponent } from '../users/users-table/users-table.component';
import { OverviewCongratsCardComponent } from './congrats-card/congrats-card.component';
import { FajrChartComponent } from './fajr-chart/fajr-chart.component';
import { InactiveCardComponent } from './inactive-card/inactive-card.component';
import { KpiCardsComponent } from './kpi-cards/kpi-cards.component';

/** Members who have not logged for this many days (or more) are «محتاجين تشجيع». */
const INACTIVE_DAYS = 3;
/** The users table shows the first page's first rows only; the full list is on /admin/users. */
const USER_ROWS = 10;
const ENCOURAGE_PREFILL = 'وحشتنا في صلاة الفجر. مستنيينك بكرة.';

type Person = Pick<AdminUserRow, 'id' | 'displayName'>;

/** «نظرة عامة»: KPIs, the 30-day chart, the people who need encouragement and the first users. */
@Component({
  imports: [
    RouterLink,
    ComposeMessageComponent,
    FajrChartComponent,
    InactiveCardComponent,
    KpiCardsComponent,
    OverviewCongratsCardComponent,
    ScopeBarComponent,
    UsersTableComponent,
  ],
  selector: 'app-admin-overview',
  styleUrl: './overview.component.scss',
  templateUrl: './overview.component.html',
})
export class OverviewComponent {
  private readonly api = inject(AdminApiService);
  private readonly hijri = inject(HijriService);
  protected readonly store = inject(AdminScopeStore);
  protected readonly errorText = authErrorText;

  protected readonly overview = signal<Overview | null>(null);
  protected readonly inactive = signal<InactiveResponse | null>(null);
  protected readonly users = signal<AdminUserRow[]>([]);
  protected readonly congratsRanking = signal<AdminRanking | null>(null);
  protected readonly congratsHint = signal(false);
  protected readonly loading = signal(false);
  protected readonly error = signal<AuthError | null>(null);

  protected readonly composeTarget = signal<ComposeTarget | null>(null);
  protected readonly composeKind = signal<'admin' | 'encouragement'>('admin');
  protected readonly composePrefill = signal('');

  /** Each load gets a number; an answer for an older scope or month is dropped. */
  private latestLoad = 0;

  constructor() {
    effect(() => {
      const scope = this.store.scope();
      const range = this.store.month().range;
      void this.store.me();
      untracked(() => {
        void this.load(scope, range, true);
      });
    });
  }

  protected reload(): void {
    void this.load(this.store.scope(), this.store.month().range, false);
  }

  protected messageAll(): void {
    const scope = this.store.scope();
    const me = this.store.me();
    if (!me || scope === 'none') {
      return;
    }
    if (scope !== 'all') {
      const group = me.groups.find(g => g.id === scope);
      if (group) {
        this.openCompose({ kind: 'group', id: group.id, name: group.name });
      }
      return;
    }
    this.openCompose(this.store.isSuperAdmin() ? { kind: 'all' } : { kind: 'pick-group', groups: me.groups });
  }

  protected messageUser(person: Person): void {
    this.openCompose({ kind: 'user', id: person.id, name: person.displayName });
  }

  protected encourageAll(): void {
    const inactive = this.inactive();
    if (!inactive || inactive.items.length === 0) {
      return;
    }
    this.composeKind.set('encouragement');
    this.composePrefill.set(ENCOURAGE_PREFILL);
    this.composeTarget.set({
      kind: 'users',
      ids: inactive.items.map(item => item.id),
      label: `${inactive.total} محتاجين تشجيع`,
    });
  }

  private openCompose(target: ComposeTarget): void {
    this.composeKind.set('admin');
    this.composePrefill.set('');
    this.composeTarget.set(target);
  }

  /** Loads the three panels in parallel. `fresh` clears what is on screen (a new scope or month). */
  private async load(scope: AdminScopeValue, range: DateRange, fresh: boolean): Promise<void> {
    const id = ++this.latestLoad;
    if (fresh) {
      this.overview.set(null);
      this.inactive.set(null);
      this.users.set([]);
      this.congratsRanking.set(null);
      this.congratsHint.set(false);
    }
    this.loading.set(true);
    this.error.set(null);

    const congratsScope = this.resolveCongratsScope(scope);
    const prevMonth = currentAndPrevious(this.hijri.today()).previous;

    const full = this.store.canManageAll();
    const [overview, inactive, users, congrats] = await Promise.all([
      this.api.overview(scope, range),
      full ? this.api.inactive(scope, INACTIVE_DAYS) : Promise.resolve(null),
      full ? this.api.users(scope, { range, page: 1 }) : Promise.resolve(null),
      congratsScope ? this.api.rankings(prevMonth, congratsScope) : Promise.resolve(null),
    ]);
    if (id !== this.latestLoad) {
      return;
    }

    let failure: AuthError | null = null;
    if (overview.ok) {
      this.overview.set(overview.value);
    } else {
      failure = overview.error;
    }
    if (inactive) {
      if (inactive.ok) {
        this.inactive.set(inactive.value);
      } else {
        failure ??= inactive.error;
      }
    }
    if (users) {
      if (users.ok) {
        this.users.set(users.value.items.slice(0, USER_ROWS));
      } else {
        failure ??= users.error;
      }
    }
    this.congratsHint.set(this.shouldShowHint(scope));
    this.congratsRanking.set(congrats && congrats.ok ? congrats.value : null);
    this.error.set(failure);
    this.loading.set(false);
  }

  private shouldShowHint(scope: AdminScopeValue): boolean {
    if (this.store.isSuperAdmin() || scope !== 'all') {
      return false;
    }
    const groups = this.store.me()?.groups ?? [];
    return groups.length > 1;
  }

  private resolveCongratsScope(scope: AdminScopeValue): AdminScopeValue | null {
    if (scope === 'none') {
      return null;
    }
    if (this.store.isSuperAdmin() || scope !== 'all') {
      return scope;
    }
    const groups = this.store.me()?.groups ?? [];
    return groups.length === 1 ? groups[0].id : null;
  }
}
