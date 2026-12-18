import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Injectable, Signal, computed, effect, inject } from '@angular/core';
import { SwPush } from '@angular/service-worker';
import { firstValueFrom } from 'rxjs';
import { silentHttpContext } from './http-error.interceptor';
import { LocalStore } from './local-store.service';
import { InboxMessage, InboxResponse } from './models';

/** The server takes at most 100 ids per read call. */
const READ_BATCH = 100;
/** Coming back to the tab refreshes at most this often. */
const VISIBLE_REFRESH_MS = 5 * 60_000;
/** First load after start-up or sign-in; the cache is on screen meanwhile. */
const START_DELAY_MS = 1500;

/**
 * The member inbox. Offline-first: the last answer is cached in `inboxCache`, reads are
 * applied to the cache at once and queued in `pendingReads`, then sent in one batch call. A guest never causes a
 * request.
 */
@Injectable({ providedIn: 'root' })
export class InboxService {
  private readonly store = inject(LocalStore);
  private readonly http = inject(HttpClient);

  private running: Promise<void> | null = null;
  private flushing: Promise<void> = Promise.resolve();
  private lastRefreshAt = 0;
  private timer: ReturnType<typeof setTimeout> | undefined;

  /** Newest first. A message read on this device counts as read even before the server knows. */
  readonly messages: Signal<InboxMessage[]> = computed(() => {
    const s = this.store.settings();
    const pending = new Set(s.pendingReads);
    return (s.inboxCache?.items ?? []).map(m => (!m.read && pending.has(m.id) ? { ...m, read: true } : m));
  });
  readonly unread: Signal<number> = computed(() => this.messages().filter(m => !m.read).length);

  /** The signed-in user whose inbox is shown, or null (guest, or session expired). */
  private readonly sessionUser = computed(() => {
    const account = this.store.settings().account;
    return account && !account.sessionExpired ? account.userId : null;
  });

  constructor() {
    const destroyRef = inject(DestroyRef);
    const onVisible = () => {
      if (document.visibilityState === 'visible' && Date.now() - this.lastRefreshAt >= VISIBLE_REFRESH_MS) {
        this.schedule(0);
      }
    };
    const onOnline = () => {
      if (this.store.settings().pendingReads.length > 0) {
        this.schedule(0);
      }
    };
    document.addEventListener('visibilitychange', onVisible);
    window.addEventListener('online', onOnline);

    // A push while the app is open is most likely a new message (message pushes carry no text, Decision 12).
    const swPush = inject(SwPush, { optional: true });
    const pushes = swPush?.isEnabled ? swPush.messages.subscribe(() => this.schedule(0)) : null;

    destroyRef.onDestroy(() => {
      document.removeEventListener('visibilitychange', onVisible);
      window.removeEventListener('online', onOnline);
      pushes?.unsubscribe();
      clearTimeout(this.timer);
    });

    effect(() => {
      if (this.store.ready() && this.sessionUser()) {
        this.schedule(START_DELAY_MS);
      }
    });
  }

  /** Sends queued reads, then reloads the inbox. One at a time; resolves when done and never throws. */
  refresh(): Promise<void> {
    clearTimeout(this.timer);
    this.running ??= this.run().finally(() => (this.running = null));
    return this.running;
  }

  /** Marks messages read on the device now and tells the server in the background (queued while offline). */
  async markRead(ids: number[]): Promise<void> {
    await this.store.loaded;
    const s = this.store.settings();
    const cache = s.inboxCache;
    if (!s.account || !cache) {
      return;
    }
    const pending = new Set(s.pendingReads);
    const unread = new Set(cache.items.filter(m => !m.read && !pending.has(m.id)).map(m => m.id));
    const fresh = [...new Set(ids)].filter(id => unread.has(id));
    if (fresh.length === 0) {
      return;
    }

    const now = new Set(fresh);
    await this.store.setSettings(
      {
        inboxCache: {
          unread: Math.max(0, cache.unread - fresh.length),
          items: cache.items.map(m => (now.has(m.id) ? { ...m, read: true } : m)),
        },
        pendingReads: [...s.pendingReads, ...fresh],
      },
      { fromServer: true },
    );

    if (this.canCall()) {
      try {
        await this.flush();
      } catch (err) {
        await this.handleError(err);
      }
    }
  }

  private schedule(delayMs: number): void {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => void this.refresh(), delayMs);
  }

  private canCall(): boolean {
    return this.sessionUser() !== null && navigator.onLine !== false;
  }

  private async run(): Promise<void> {
    await this.store.loaded;
    if (!this.canCall()) {
      return;
    }
    const user = this.sessionUser();
    try {
      await this.flush();
    } catch (err) {
      if (await this.handleError(err)) {
        return;
      }
      // Reads stay queued; the inbox can still load.
    }
    try {
      const inbox = await firstValueFrom(
        this.http.get<InboxResponse>('/api/messages', { context: silentHttpContext() }),
      );
      // A logout (or another sign-in) while the call was out must not bring the old inbox back.
      if (this.sessionUser() === user) {
        await this.store.setSettings({ inboxCache: inbox }, { fromServer: true });
      }
      this.lastRefreshAt = Date.now();
    } catch (err) {
      await this.handleError(err);
    }
  }

  /** Sends every queued id in batches, one flush at a time. Throws on the first failed batch. */
  private flush(): Promise<void> {
    const next = this.flushing.then(() => this.flushNow());
    this.flushing = next.catch(() => undefined);
    return next;
  }

  private async flushNow(): Promise<void> {
    const queued = this.store.settings().pendingReads;
    for (let i = 0; i < queued.length; i += READ_BATCH) {
      const batch = queued.slice(i, i + READ_BATCH);
      await firstValueFrom(
        this.http.post<void>('/api/messages/read', { ids: batch }, { context: silentHttpContext() }),
      );
      const sent = new Set(batch);
      const left = this.store.settings().pendingReads.filter(id => !sent.has(id));
      await this.store.setSettings({ pendingReads: left }, { fromServer: true });
    }
  }

  /** A 401 ends the session on this device (like SyncService). Returns true when it did. */
  private async handleError(err: unknown): Promise<boolean> {
    if (err instanceof HttpErrorResponse && err.status === 401) {
      const account = this.store.settings().account;
      if (account) {
        await this.store.setSettings({ account: { ...account, sessionExpired: true } }, { fromServer: true });
      }
      return true;
    }
    return false;
  }
}
