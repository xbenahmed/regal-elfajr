import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, Signal, computed, inject, signal } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import type { AuthResult } from './auth.service';
import { AUTH_ERRORS, AuthError } from './auth-errors';
import { silentHttpContext } from './http-error.interceptor';
import { LocalStore } from './local-store.service';
import type { BoardRef, CachedBoard, Leaderboard, MonthRef, MyRanks } from './models';
import { monthKey } from './ranking-months';

export const LEADERBOARD_CACHE_TTL_MS = 5 * 60 * 1000;
export const MAX_CACHED_BOARDS = 6;

export function boardCacheKey(ref: BoardRef, month: MonthRef): string {
  const m = monthKey(month);
  return ref.kind === 'global' ? `global:${m}` : `group:${ref.id}:${m}`;
}

/**
 * Member leaderboards & personal standings (M4 Task 11).
 * Injected only by lazy screens (Honor / Groups) so it stays out of initial JS.
 * A guest or expired session makes ZERO HTTP calls.
 */
@Injectable({ providedIn: 'root' })
export class LeaderboardService {
  private readonly store = inject(LocalStore);
  private readonly http = inject(HttpClient);

  private readonly busy = signal(false);

  readonly loading: Signal<boolean> = this.busy.asReadonly();
  readonly myRanks: Signal<MyRanks | null> = computed(() => this.store.settings().myRanksCache?.data ?? null);
  readonly myRanksFetchedAt: Signal<string | null> = computed(() => this.store.settings().myRanksCache?.fetchedAt ?? null);

  private readonly sessionUser = computed(() => {
    const account = this.store.settings().account;
    return account && !account.sessionExpired ? account.userId : null;
  });

  board(ref: BoardRef, month: MonthRef): Signal<CachedBoard | null> {
    const key = boardCacheKey(ref, month);
    return computed(() => this.store.settings().leaderboardCache?.[key] ?? null);
  }

  async refreshBoard(ref: BoardRef, month: MonthRef, force = false): Promise<AuthResult<Leaderboard>> {
    await this.store.loaded;
    const user = this.sessionUser();
    if (!user) {
      return { ok: false, error: 'error' };
    }

    const key = boardCacheKey(ref, month);
    const cached = this.store.settings().leaderboardCache?.[key] ?? null;
    if (!force && cached && this.isFresh(cached.fetchedAt)) {
      return { ok: true, value: cached.data };
    }
    if (typeof navigator !== 'undefined' && navigator.onLine === false) {
      return { ok: false, error: 'offline' };
    }

    const params = new HttpParams().set('hy', String(month.hy)).set('hm', String(month.hm));
    const url =
      ref.kind === 'global'
        ? '/api/leaderboard'
        : `/api/groups/${encodeURIComponent(ref.id)}/leaderboard`;

    const result = await this.fetch(() =>
      this.http.get<Leaderboard>(url, { params, context: silentHttpContext() }),
    );
    if (!result.ok) {
      return result;
    }

    if (this.sessionUser() === user) {
      const current = this.store.settings().leaderboardCache ?? {};
      const next: Record<string, CachedBoard> = {
        ...current,
        [key]: { data: result.value, fetchedAt: new Date().toISOString() },
      };
      const entries = Object.entries(next);
      if (entries.length > MAX_CACHED_BOARDS) {
        entries.sort((a, b) => Date.parse(b[1].fetchedAt) - Date.parse(a[1].fetchedAt));
        const pruned = Object.fromEntries(entries.slice(0, MAX_CACHED_BOARDS));
        await this.store.setSettings({ leaderboardCache: pruned }, { fromServer: true });
      } else {
        await this.store.setSettings({ leaderboardCache: next }, { fromServer: true });
      }
    }

    return result;
  }

  async refreshMine(force = false): Promise<AuthResult<MyRanks>> {
    await this.store.loaded;
    const user = this.sessionUser();
    if (!user) {
      return { ok: false, error: 'error' };
    }

    const cached = this.store.settings().myRanksCache;
    if (!force && cached && this.isFresh(cached.fetchedAt)) {
      return { ok: true, value: cached.data };
    }
    if (typeof navigator !== 'undefined' && navigator.onLine === false) {
      return { ok: false, error: 'offline' };
    }

    const result = await this.fetch(() =>
      this.http.get<MyRanks>('/api/leaderboard/me', { context: silentHttpContext() }),
    );
    if (result.ok && this.sessionUser() === user) {
      await this.store.setSettings(
        { myRanksCache: { data: result.value, fetchedAt: new Date().toISOString() } },
        { fromServer: true },
      );
    }
    return result;
  }

  private isFresh(fetchedAt: string): boolean {
    const stamp = Date.parse(fetchedAt);
    return Number.isFinite(stamp) && Date.now() - stamp < LEADERBOARD_CACHE_TTL_MS;
  }

  private async fetch<T>(request: () => Observable<T>): Promise<AuthResult<T>> {
    this.busy.set(true);
    try {
      return { ok: true, value: await firstValueFrom(request()) };
    } catch (err) {
      if (err instanceof HttpErrorResponse) {
        if (err.status === 401) {
          const account = this.store.settings().account;
          if (account) {
            await this.store.setSettings({ account: { ...account, sessionExpired: true } }, { fromServer: true });
          }
          return { ok: false, error: 'error' };
        }
        if (err.status === 0) {
          return { ok: false, error: 'offline' };
        }
        const code = (err.error as { code?: string } | null)?.code;
        if (code && AUTH_ERRORS.includes(code as AuthError)) {
          return { ok: false, error: code as AuthError };
        }
      }
      return { ok: false, error: 'error' };
    } finally {
      this.busy.set(false);
    }
  }
}
