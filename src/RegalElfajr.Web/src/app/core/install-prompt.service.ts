import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { ClockService } from './clock.service';
import { LocalStore } from './local-store.service';
import { isIos } from './push-support';

export interface BeforeInstallPromptEvent extends Event {
  prompt(): Promise<void>;
  readonly userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

export type InstallSheetMode = 'ios-safari' | 'ios-browser' | 'manual';

const IOS_COOLDOWN_MS = 14 * 24 * 60 * 60 * 1000;

export function isStandaloneDisplay(): boolean {
  if (typeof window === 'undefined') return false;
  const nav = navigator as Navigator & { standalone?: boolean };
  return nav.standalone === true || window.matchMedia?.('(display-mode: standalone)').matches === true;
}

export function isIosNonSafari(userAgent: string): boolean {
  return /CriOS|FxiOS|EdgiOS|OPiOS|FBAN|FBAV|Instagram|Line\/|Twitter/i.test(userAgent);
}

/**
 * Captures `beforeinstallprompt` on Chrome/Edge, detects iOS Safari vs non-Safari browsers,
 * and exposes an always-reachable install row + instructions sheet for non-standalone sessions.
 */
@Injectable({ providedIn: 'root' })
export class InstallPromptService {
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly deferred = signal<BeforeInstallPromptEvent | null>(null);
  private readonly installed = signal(isStandaloneDisplay());
  private readonly sheetModeSignal = signal<InstallSheetMode | null>(null);

  readonly standalone = this.installed.asReadonly();
  readonly sheetMode = this.sheetModeSignal.asReadonly();

  readonly isIosDevice = computed(() =>
    typeof navigator === 'undefined' ? false : isIos(navigator.userAgent, navigator.maxTouchPoints ?? 0),
  );
  readonly isNonSafariIos = computed(() =>
    typeof navigator === 'undefined' ? false : this.isIosDevice() && isIosNonSafari(navigator.userAgent),
  );

  readonly canInstall = computed(() => this.deferred() !== null && !this.installed());
  /** Always visible in Account unless the app is already installed/running standalone (B2). */
  readonly showInstallRow = computed(() => !this.installed());

  readonly cardVisible = computed(
    () => this.canInstall() && this.store.ready() && this.store.settings().installCardDismissedAt === null,
  );

  /** Auto-show dismissible iOS instructions card only on non-standalone iOS (14-day cooldown). */
  readonly iosCardVisible = computed(() => {
    if (!this.store.ready() || this.installed() || !this.isIosDevice()) return false;
    const dismissedAt = this.store.settings().iosInstallDismissedAt;
    if (!dismissedAt) return true;
    const elapsed = this.clock.now().getTime() - Date.parse(dismissedAt);
    return Number.isNaN(elapsed) || elapsed >= IOS_COOLDOWN_MS;
  });

  constructor() {
    if (typeof window === 'undefined') return;

    const onBeforeInstall = (event: Event): void => {
      event.preventDefault();
      this.deferred.set(event as BeforeInstallPromptEvent);
    };
    const onInstalled = (): void => {
      this.installed.set(true);
      this.deferred.set(null);
      this.sheetModeSignal.set(null);
    };

    window.addEventListener('beforeinstallprompt', onBeforeInstall);
    window.addEventListener('appinstalled', onInstalled);
    this.destroyRef.onDestroy(() => {
      window.removeEventListener('beforeinstallprompt', onBeforeInstall);
      window.removeEventListener('appinstalled', onInstalled);
    });
  }

  async install(): Promise<'accepted' | 'dismissed' | 'unavailable'> {
    const promptEvent = this.deferred();
    if (!promptEvent) {
      this.openSheet();
      return 'unavailable';
    }

    this.deferred.set(null);
    await promptEvent.prompt();
    const { outcome } = await promptEvent.userChoice;
    if (outcome === 'accepted') {
      this.installed.set(true);
      this.sheetModeSignal.set(null);
    }
    return outcome;
  }

  openSheet(): void {
    if (this.installed()) return;
    if (this.isIosDevice()) {
      this.sheetModeSignal.set(this.isNonSafariIos() ? 'ios-browser' : 'ios-safari');
    } else {
      this.sheetModeSignal.set('manual');
    }
  }

  closeSheet(): void {
    this.sheetModeSignal.set(null);
  }

  async dismiss(): Promise<void> {
    await this.store.setSetting('installCardDismissedAt', this.clock.now().toISOString());
  }

  async dismissIos(): Promise<void> {
    await this.store.setSetting('iosInstallDismissedAt', this.clock.now().toISOString());
  }
}
