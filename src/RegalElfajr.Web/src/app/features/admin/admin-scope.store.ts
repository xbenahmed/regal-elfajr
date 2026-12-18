import { Injectable, Signal, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';
import type { AuthError } from '../../core/auth-errors';
import { ClockService } from '../../core/clock.service';
import { HIJRI_MONTHS, HijriService } from '../../core/hijri.service';
import { AdminApiService } from './admin-api.service';
import type { AdminMe, AdminScopeValue, DateRange } from './admin.models';

/**
 * Admin shell state: who the admin is, the group scope (`?g=`) and the current Hijri month.
 * The scope lives in the URL, so a refresh or a shared link keeps it.
 */
@Injectable({ providedIn: 'root' })
export class AdminScopeStore {
  private readonly api = inject(AdminApiService);
  private readonly router = inject(Router);
  private readonly hijri = inject(HijriService);
  private readonly clock = inject(ClockService);

  private readonly meState = signal<AdminMe | null>(null);
  private readonly meErrorState = signal<AuthError | null>(null);
  private loading: Promise<void> | null = null;

  readonly me: Signal<AdminMe | null> = this.meState.asReadonly();
  readonly meError: Signal<AuthError | null> = this.meErrorState.asReadonly();
  readonly canManageAll = computed(() => this.me()?.capabilities.manageAllGroups ?? false);
  readonly isSuperAdmin = this.canManageAll;

  private readonly scopeState = signal<AdminScopeValue>(this.readScope());
  readonly scope: Signal<AdminScopeValue> = this.scopeState.asReadonly();

  /** The current Hijri month. `range.to` never passes today (the server rejects `to > today + 1`). */
  readonly month = computed<{ year: number; month: number; name: string; range: DateRange }>(() => {
    const h = this.hijri.today();
    const r = this.hijri.monthRange(h.year, h.month);
    const today = this.clock.today();
    return {
      year: h.year,
      month: h.month,
      name: HIJRI_MONTHS[h.month - 1],
      range: { from: r.from, to: r.to < today ? r.to : today },
    };
  });

  readonly today = this.clock.today;

  constructor() {
    this.router.events
      .pipe(filter((event): event is NavigationEnd => event instanceof NavigationEnd))
      .subscribe(() => this.scopeState.set(this.readScope()));
  }

  /** Loads `/api/admin/me` once. A failed load clears the memo, so calling `load()` again retries it. */
  load(): Promise<void> {
    this.loading ??= this.fetchMe();
    return this.loading;
  }

  /** Fetches `/api/admin/me` again (after a group is created, renamed or switched off, the scope list changes). */
  reload(): Promise<void> {
    this.loading = this.fetchMe();
    return this.loading;
  }

  setScope(value: AdminScopeValue): Promise<boolean> {
    return this.router.navigate([], {
      queryParams: { g: value === 'all' ? null : value },
      queryParamsHandling: 'merge',
    });
  }

  private async fetchMe(): Promise<void> {
    const result = await this.api.me();
    if (result.ok) {
      this.meState.set(result.value);
      this.meErrorState.set(null);
      return;
    }
    this.meErrorState.set(result.error);
    this.loading = null;
  }

  private readScope(): AdminScopeValue {
    const g: unknown = this.router.parseUrl(this.router.url).queryParams['g'];
    return typeof g === 'string' && g !== '' ? g : 'all';
  }
}
