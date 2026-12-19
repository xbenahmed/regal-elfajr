import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Injectable, computed, effect, inject, signal } from '@angular/core';
import { SwPush } from '@angular/service-worker';
import { firstValueFrom } from 'rxjs';
import { ClockService } from './clock.service';
import { governorateById } from './governorates';
import { silentHttpContext } from './http-error.interceptor';
import { LocalStore } from './local-store.service';
import { PushDiagnosticResponse, PushSubscriptionRequest } from './models';
import { buildPushRequest, deviceTimeZone, pushGovernorate } from './push-request';
import { PushState, pushState } from './push-support';
import { AzkarMinutes, AzkarPeriod, AzkarReminders, ReminderMinutes, ReminderPrayer, Reminders } from './reminders';

export type EnableResult = 'on' | 'denied' | 'offline' | 'unavailable' | 'error';
export type TestOutcome = {
  kind: 'sent' | 'rate-limited' | 'gone' | 'offline' | 'error';
  diagnostic?: PushDiagnosticResponse;
};
export type TestResult = TestOutcome['kind'];

const SYNC_DEBOUNCE_MS = 1000;

/**
 * Prayer reminders (Web Push). Anonymous: the server only learns the governorate id, time zone, digits, the reminder
 * choices and (opt-in) whether Fajr is logged today. Every choice is written to IndexedDB first; the server copy is
 * reconciled in the background and retried when the device is back online.
 * Injected only by Today and Account, so it stays out of the initial bundle.
 */
@Injectable({ providedIn: 'root' })
export class PushService {
  private readonly store = inject(LocalStore);
  private readonly swPush = inject(SwPush);
  private readonly http = inject(HttpClient);
  private readonly clock = inject(ClockService);

  private readonly browserSub = signal<PushSubscription | null>(null);
  private readonly permission = signal<NotificationPermission | 'unsupported'>(
    typeof Notification === 'undefined' ? 'unsupported' : Notification.permission,
  );
  private readonly swReady = signal(false);
  private readonly pending = signal(false);
  private keyChecked = false;
  private chain: Promise<void> = Promise.resolve();
  private timer: ReturnType<typeof setTimeout> | undefined;

  readonly state = computed<PushState>(() => {
    const s = this.store.settings();
    return pushState({
      userAgent: navigator.userAgent,
      maxTouchPoints: navigator.maxTouchPoints ?? 0,
      standalone: isStandalone(),
      hasServiceWorker: 'serviceWorker' in navigator,
      hasPushManager: typeof PushManager !== 'undefined',
      hasNotification: typeof Notification !== 'undefined',
      swPushEnabled: this.swPush.isEnabled,
      permission: this.permission(),
      hasSubscription: this.browserSub() !== null,
      pushEnabled: s.pushEnabled,
    });
  });

  /** The card and the settings can act: the service worker is up and the device settings are loaded. */
  readonly ready = computed(() => this.swPush.isEnabled && this.swReady() && this.store.ready());

  readonly reminders = computed<Reminders>(() => this.store.settings().pushReminders);
  readonly azkarReminders = computed<AzkarReminders>(() => this.store.settings().pushAzkarReminders ?? { am: null, pm: null });
  readonly fajrLogReminder = computed(() => this.store.settings().pushFajrLogReminder);
  readonly pendingSync = this.pending.asReadonly();
  readonly lastDiagnostic = signal<PushDiagnosticResponse | null>(null);

  readonly pushGovernorate = computed(() => {
    const s = this.store.settings();
    const g = pushGovernorate(s);
    return { id: g.id, name: governorateById(g.id)?.name ?? '', fromLocation: g.fromLocation };
  });

  constructor() {
    const destroyRef = inject(DestroyRef);

    if (this.swPush.isEnabled) {
      this.swPush.subscription.subscribe(sub => this.browserSub.set(sub));
      navigator.serviceWorker.ready.then(() => this.swReady.set(true), () => undefined);
    }

    const onOnline = () => this.schedule(0);
    const onVisible = () => {
      if (document.visibilityState === 'visible') {
        this.refreshPermission();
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

    // Settings and today's Fajr/azkar logs that the server copy depends on (not pushSynced itself: no loop).
    const dependency = computed(() => {
      const s = this.store.settings();
      return JSON.stringify([
        s.pushEnabled, s.pushPaused, s.pushReminders, s.pushAzkarReminders, s.pushFajrLogReminder,
        s.digits, s.governorate, s.lat, s.lng, s.account?.userId,
      ]);
    });
    effect(() => {
      dependency();
      this.store.logsVersion();
      this.clock.today();
      if (this.ready()) {
        this.schedule(SYNC_DEBOUNCE_MS);
      }
    });
  }

  /** Call straight from the click handler: the permission prompt needs the tap's user activation. */
  async enable(): Promise<EnableResult> {
    if (this.state() === 'unsupported' || this.state() === 'ios-install-first') {
      return 'error';
    }
    // 1. Permission first, before any await (iOS and Chrome require it inside the tap).
    const permission = await Notification.requestPermission();
    this.permission.set(permission);
    if (permission !== 'granted') {
      return 'denied';
    }
    if (!navigator.onLine) {
      return 'offline';
    }

    // Resume in place without unsubscribing when the browser already holds a valid subscription (B3 و.9).
    const existingSub = this.browserSub();
    if (existingSub && this.store.settings().pushPaused && this.store.settings().pushEndpoint === existingSub.endpoint) {
      await this.store.setSettings({ pushEnabled: true, pushPaused: false });
      const req = this.currentRequest();
      if (req) {
        try {
          const diag = await firstValueFrom(
            this.http.post<PushDiagnosticResponse>(
              '/api/push/paused',
              { endpoint: req.endpoint, auth: req.keys.auth, paused: false },
              { context: silentHttpContext() },
            ),
          );
          this.lastDiagnostic.set(diag);
          await this.enqueue(() => this.sync());
          return 'on';
        } catch {
          // Fall through to full upsert if the server no longer holds this row.
        }
      }
    }

    let serverPublicKey: string;
    try {
      serverPublicKey = (await firstValueFrom(this.http.get<{ publicKey: string }>('/api/push/public-key'))).publicKey;
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 404) {
        await this.store.setSetting('pushUnavailableAt', new Date().toISOString());
        return 'unavailable';
      }
      return err instanceof HttpErrorResponse && err.status === 0 ? 'offline' : 'error';
    }

    try {
      const prevEndpoint = existingSub?.endpoint ?? this.store.settings().pushEndpoint;
      const prevAuth = existingSub?.toJSON().keys?.['auth'];
      const sub = await this.swPush.requestSubscription({ serverPublicKey });
      this.browserSub.set(sub);
      const replaced = prevEndpoint && prevEndpoint !== sub.endpoint ? { endpoint: prevEndpoint, auth: prevAuth } : null;
      await this.store.setSettings({
        pushEnabled: true,
        pushPaused: false,
        pushServerKey: serverPublicKey,
        pushEndpoint: sub.endpoint,
        pushUnavailableAt: null,
        pushSynced: null,
        pushFajrLoggedSynced: null,
        pushAzkarAmLoggedSynced: null,
        pushAzkarPmLoggedSynced: null,
      });
      this.keyChecked = true;
      await this.enqueue(() => this.sync(replaced));
      return 'on';
    } catch (err) {
      console.error('Could not subscribe to push', err);
      return 'error';
    }
  }

  /** Pauses reminders on the server while keeping the exact same browser subscription and EndpointHash (B3 و.9). */
  async disable(): Promise<void> {
    const request = this.currentRequest();
    await this.store.setSettings({ pushEnabled: false, pushPaused: true });
    this.pending.set(false);
    if (request) {
      try {
        const diag = await firstValueFrom(
          this.http.post<PushDiagnosticResponse>(
            '/api/push/paused',
            { endpoint: request.endpoint, auth: request.keys.auth, paused: true },
            { context: silentHttpContext() },
          ),
        );
        this.lastDiagnostic.set(diag);
      } catch {
        // Offline: pause will be reconciled when connectivity returns.
      }
    }
  }

  async setReminder(prayer: ReminderPrayer, minutes: ReminderMinutes | null): Promise<void> {
    const next: Reminders = { ...this.store.settings().pushReminders, [prayer]: minutes };
    await this.store.setSetting('pushReminders', next);
    this.schedule(0);
  }

  async setAzkarReminder(period: AzkarPeriod, minutes: AzkarMinutes | null): Promise<void> {
    const current = this.store.settings().pushAzkarReminders ?? { am: null, pm: null };
    await this.store.setSetting('pushAzkarReminders', { ...current, [period]: minutes });
    this.schedule(0);
  }

  async setFajrLogReminder(on: boolean): Promise<void> {
    await this.store.setSetting('pushFajrLogReminder', on);
    this.schedule(0);
  }

  async refreshDiagnostics(): Promise<void> {
    const request = this.currentRequest();
    if (!request || !navigator.onLine) return;
    try {
      const diag = await firstValueFrom(
        this.http.post<PushDiagnosticResponse>(
          '/api/push/diagnostics',
          { endpoint: request.endpoint, auth: request.keys.auth },
          { context: silentHttpContext() },
        ),
      );
      this.lastDiagnostic.set(diag);
    } catch {
      // Ignore offline/transient diagnostic read failures.
    }
  }

  async sendTest(): Promise<TestOutcome> {
    const request = this.currentRequest();
    if (!request) {
      return { kind: 'gone' };
    }
    try {
      const diagnostic = await firstValueFrom(
        this.http.post<PushDiagnosticResponse>('/api/push/test', { endpoint: request.endpoint, auth: request.keys.auth }),
      );
      this.lastDiagnostic.set(diagnostic);
      return { kind: 'sent', diagnostic };
    } catch (err) {
      if (!(err instanceof HttpErrorResponse)) {
        return { kind: 'error' };
      }
      const diagnostic = err.error && typeof err.error === 'object' && 'subscriptionId' in err.error
        ? (err.error as PushDiagnosticResponse)
        : undefined;
      if (diagnostic) this.lastDiagnostic.set(diagnostic);
      switch (err.status) {
        case 0:
          return { kind: 'offline' };
        case 429:
          return { kind: 'rate-limited', diagnostic };
        case 404:
        case 410:
          await this.store.setSettings({ pushEnabled: false, pushPaused: false, pushSynced: null });
          return { kind: 'gone', diagnostic };
        default:
          return { kind: 'error', diagnostic };
      }
    }
  }

  async sendScheduledTest(): Promise<TestOutcome> {
    const request = this.currentRequest();
    if (!request) {
      return { kind: 'gone' };
    }
    try {
      const diagnostic = await firstValueFrom(
        this.http.post<PushDiagnosticResponse>('/api/push/test-scheduled', { endpoint: request.endpoint, auth: request.keys.auth }),
      );
      this.lastDiagnostic.set(diagnostic);
      return { kind: 'sent', diagnostic };
    } catch (err) {
      if (!(err instanceof HttpErrorResponse)) {
        return { kind: 'error' };
      }
      switch (err.status) {
        case 0:
          return { kind: 'offline' };
        case 429:
          return { kind: 'rate-limited' };
        case 404:
        case 410:
          await this.store.setSettings({ pushEnabled: false, pushPaused: false, pushSynced: null });
          return { kind: 'gone' };
        default:
          return { kind: 'error' };
      }
    }
  }

  // ---- background reconciliation ---------------------------------------------------------------------------

  private schedule(delayMs: number): void {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => void this.enqueue(() => this.reconcile()), delayMs);
  }

  private enqueue(work: () => Promise<void>): Promise<void> {
    this.chain = this.chain.then(work, work).catch(err => console.error('Push sync failed', err));
    return this.chain;
  }

  private refreshPermission(): void {
    if (typeof Notification !== 'undefined') {
      this.permission.set(Notification.permission);
    }
  }

  private async reconcile(): Promise<void> {
    if (!this.store.ready() || !this.swPush.isEnabled || !this.store.settings().pushEnabled) {
      return;
    }
    this.refreshPermission();
    if (this.permission() !== 'granted') {
      return;
    }

    let sub = this.browserSub();
    // Re-subscribe silently when the browser dropped the subscription (ngsw does not handle pushsubscriptionchange).
    if (!sub && this.store.settings().pushServerKey) {
      sub = await this.resubscribe(this.store.settings().pushServerKey!);
    }
    // Key rotation: the server key changed, so every old subscription is useless.
    if (sub && navigator.onLine && !this.keyChecked) {
      this.keyChecked = true;
      sub = (await this.checkServerKey(sub)) ?? sub;
    }
    if (!sub) {
      return;
    }
    if (sub.endpoint !== this.store.settings().pushEndpoint) {
      await this.store.setSettings({ pushEndpoint: sub.endpoint, pushSynced: null, pushFajrLoggedSynced: null });
    }
    await this.sync();
  }

  private async resubscribe(serverPublicKey: string): Promise<PushSubscription | null> {
    try {
      const sub = await this.swPush.requestSubscription({ serverPublicKey });
      this.browserSub.set(sub);
      return sub;
    } catch {
      return null;
    }
  }

  private async checkServerKey(sub: PushSubscription): Promise<PushSubscription | null> {
    try {
      const { publicKey } = await firstValueFrom(
        this.http.get<{ publicKey: string }>('/api/push/public-key', { context: silentHttpContext() }),
      );
      const saved = this.store.settings().pushServerKey;
      if (saved && saved !== publicKey) {
        const oldEndpoint = sub.endpoint;
        const oldAuth = sub.toJSON().keys?.['auth'];
        await sub.unsubscribe();
        const fresh = await this.swPush.requestSubscription({ serverPublicKey: publicKey });
        this.browserSub.set(fresh);
        await this.store.setSettings({
          pushServerKey: publicKey,
          pushEndpoint: fresh.endpoint,
          pushSynced: null,
          pushFajrLoggedSynced: null,
          pushAzkarAmLoggedSynced: null,
          pushAzkarPmLoggedSynced: null,
        });
        await this.sync(oldEndpoint !== fresh.endpoint ? { endpoint: oldEndpoint, auth: oldAuth } : null);
        return fresh;
      }
      if (!saved) {
        await this.store.setSetting('pushServerKey', publicKey);
      }
    } catch {
      // offline, or reminders unavailable: nothing to rotate
    }
    return null;
  }

  private currentRequest(): PushSubscriptionRequest | null {
    const sub = this.browserSub();
    return sub ? buildPushRequest(this.store.settings(), sub.toJSON(), deviceTimeZone()) : null;
  }

  /** PUTs the registration when it differs from what the server accepted last, then pings logged habits. */
  private async sync(replaced: { endpoint: string; auth?: string } | null = null): Promise<void> {
    const request = this.currentRequest();
    if (!request || !this.store.settings().pushEnabled) {
      return;
    }
    const payload: PushSubscriptionRequest = replaced
      ? { ...request, replacesEndpoint: replaced.endpoint, replacesAuth: replaced.auth }
      : request;
    const json = JSON.stringify(request);
    if (replaced || json !== this.store.settings().pushSynced) {
      this.pending.set(true);
      try {
        await firstValueFrom(
          this.http.put('/api/push/subscription', payload, { context: silentHttpContext() }),
        );
        await this.store.setSetting('pushSynced', json);
      } catch (err) {
        if (err instanceof HttpErrorResponse && err.status === 403) {
          // The server holds this endpoint with another auth secret: start clean on the next sync.
          await this.store.setSettings({ pushEnabled: false, pushSynced: null });
        }
        return; // offline or server trouble: stays pending, retried on `online` / next change
      }
    }
    this.pending.set(false);
    await this.pingHabitsLogged(request);
  }

  private async pingHabitsLogged(request: PushSubscriptionRequest): Promise<void> {
    const today = this.clock.today();
    const logs = await this.store.logsBetween(today, today);
    const checks: { habit: 'fajr' | 'azkar_am' | 'azkar_pm'; active: boolean; settingKey: 'pushFajrLoggedSynced' | 'pushAzkarAmLoggedSynced' | 'pushAzkarPmLoggedSynced' }[] = [
      { habit: 'fajr', active: request.fajrLogReminder, settingKey: 'pushFajrLoggedSynced' },
      { habit: 'azkar_am', active: Boolean(request.azkar?.am), settingKey: 'pushAzkarAmLoggedSynced' },
      { habit: 'azkar_pm', active: Boolean(request.azkar?.pm), settingKey: 'pushAzkarPmLoggedSynced' },
    ];
    for (const c of checks) {
      if (!c.active) continue;
      const logged = logs.some(l => l.habitKey === c.habit && l.value > 0);
      const stamp = `${today}:${logged}`;
      if (stamp === this.store.settings()[c.settingKey]) continue;
      try {
        await firstValueFrom(
          this.http.post(
            '/api/push/habit-logged',
            { endpoint: request.endpoint, auth: request.keys.auth, date: today, habit: c.habit, logged },
            { context: silentHttpContext() },
          ),
        );
        await this.store.setSetting(c.settingKey, stamp);
      } catch {
        // retried on the next change or when the device is back online
      }
    }
  }
}

function isStandalone(): boolean {
  const nav = navigator as Navigator & { standalone?: boolean };
  return nav.standalone === true || window.matchMedia?.('(display-mode: standalone)').matches === true;
}

