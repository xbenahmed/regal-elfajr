import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Injectable, effect, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { nextDelay } from './account-rules';
import { silentHttpContext } from './http-error.interceptor';
import { LocalStore } from './local-store.service';
import { DailyLog, SyncLogDto, SyncRequest, SyncResponse } from './models';
import { applyServerProfile, profileFromSettings } from './profile-sync';
import { deviceTimeZone } from './push-request';

export type SyncStatus = 'idle' | 'syncing' | 'offline' | 'error';

const BATCH = 500;
const MAX_ROUNDS = 20;
const DEBOUNCE_MS = 2000;

const toDto = (r: DailyLog): SyncLogDto => ({ date: r.date, habitKey: r.habitKey, value: r.value, updatedAt: r.updatedAt });

/**
 * Background sync of logs and profile with POST /api/sync. Offline-first: every action is already in IndexedDB;
 * this only reconciles. A guest (no account) never causes a request.
 */
@Injectable({ providedIn: 'root' })
export class SyncService {
  private readonly store = inject(LocalStore);
  private readonly http = inject(HttpClient);

  private readonly statusState = signal<SyncStatus>('idle');
  private readonly pending = signal(0);
  private chain: Promise<void> = Promise.resolve();
  private timer: ReturnType<typeof setTimeout> | undefined;
  private failures = 0;

  readonly status = this.statusState.asReadonly();
  readonly pendingCount = this.pending.asReadonly();
  /** ISO time of the last completed sync (device copy). */
  readonly lastSyncAt = () => this.store.settings().lastSyncAt;

  constructor() {
    const destroyRef = inject(DestroyRef);
    const onOnline = () => this.schedule(0);
    const onVisible = () => {
      if (document.visibilityState === 'visible') {
        this.schedule(0);
      }
    };
    window.addEventListener('online', onOnline);
    document.addEventListener('visibilitychange', onVisible);
    destroyRef.onDestroy(() => {
      window.removeEventListener('online', onOnline);
      document.removeEventListener('visibilitychange', onVisible);
      clearTimeout(this.timer);
    });

    // Account change, any log write, or a dirty profile: sync soon (debounced).
    effect(() => {
      const s = this.store.settings();
      this.store.logsVersion();
      void [s.account?.userId, s.account?.sessionExpired, s.profileDirty];
      if (this.store.ready() && s.account) {
        void this.store.countUnsynced().then(n => this.pending.set(n));
        this.schedule(DEBOUNCE_MS);
      } else {
        this.pending.set(0);
      }
    });
  }

  /** Runs one full sync now (queued behind a running one). Resolves when done; never throws. */
  syncNow(): Promise<void> {
    clearTimeout(this.timer);
    this.chain = this.chain.then(() => this.run()).catch(() => undefined);
    return this.chain;
  }

  private schedule(delayMs: number): void {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => void this.syncNow(), delayMs);
  }

  private async run(): Promise<void> {
    await this.store.loaded;
    const account = this.store.settings().account;
    if (!account || account.sessionExpired) {
      return;
    }
    if (typeof navigator !== 'undefined' && navigator.onLine === false) {
      this.statusState.set('offline');
      return;
    }

    this.statusState.set('syncing');
    try {
      for (let round = 0; round < MAX_ROUNDS; round++) {
        const more = await this.round();
        if (!more) {
          break;
        }
      }
      this.failures = 0;
      this.statusState.set('idle');
    } catch (err) {
      await this.fail(err);
    }
    this.pending.set(await this.store.countUnsynced());
  }

  /** One request. Returns true when another one is needed right away. */
  private async round(): Promise<boolean> {
    const before = this.store.settings();
    const batch = await this.store.unsyncedLogs(BATCH);
    const sentProfile = before.profileDirty ? profileFromSettings(before) : null;
    const request: SyncRequest = {
      cursor: before.syncCursor,
      timeZone: deviceTimeZone(),
      profile: sentProfile,
      logs: batch.map(toDto),
    };

    const response = await firstValueFrom(
      this.http.post<SyncResponse>('/api/sync', request, { context: silentHttpContext() }),
    );
    await this.store.applySync(batch, response, new Date().toISOString());
    await this.applyProfile(before.profileUpdatedAt, sentProfile !== null, response);
    const offset = response.hijriOffset;
    if (
      typeof offset === 'number' &&
      Number.isInteger(offset) &&
      offset >= -1 &&
      offset <= 1 &&
      offset !== this.store.settings().hijriOffset
    ) {
      await this.store.setSettings({ hijriOffset: offset }, { fromServer: true });
    }

    return response.hasMore || batch.length === BATCH;
  }

  private async applyProfile(sentStamp: string | null, sent: boolean, response: SyncResponse): Promise<void> {
    const server = response.profile;
    if (!server) {
      return;
    }
    const now = this.store.settings();
    const untouched = now.profileUpdatedAt === sentStamp;
    if (sent && untouched && (response.profileRejected || Date.parse(server.updatedAt) <= Date.parse(sentStamp ?? server.updatedAt))) {
      // Accepted (or invalid and never going to be accepted): stop re-sending it.
      await this.store.setSettings({ profileDirty: false }, { fromServer: true });
      return;
    }
    const patch = applyServerProfile(now, server);
    if (patch) {
      await this.store.setSettings(patch, { fromServer: true });
    }
  }

  private async fail(err: unknown): Promise<void> {
    if (err instanceof HttpErrorResponse && err.status === 401) {
      const account = this.store.settings().account;
      if (account) {
        await this.store.setSettings({ account: { ...account, sessionExpired: true } }, { fromServer: true });
      }
      this.statusState.set('idle');
      return;
    }
    const offline = err instanceof HttpErrorResponse && err.status === 0;
    this.statusState.set(offline ? 'offline' : 'error');
    this.schedule(nextDelay(this.failures++));
  }
}
