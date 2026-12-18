import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { ClockService } from './clock.service';
import { LocalStore } from './local-store.service';

export interface BeforeInstallPromptEvent extends Event {
  prompt(): Promise<void>;
  readonly userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

/**
 * Captures the browser's `beforeinstallprompt` event so Chrome/Edge users can install the PWA
 * from Today (dismissible and remembered on the device) or from Account at any time.
 */
@Injectable({ providedIn: 'root' })
export class InstallPromptService {
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly deferred = signal<BeforeInstallPromptEvent | null>(null);
  private readonly installed = signal(false);

  readonly canInstall = computed(() => this.deferred() !== null && !this.installed());
  readonly cardVisible = computed(
    () => this.canInstall() && this.store.ready() && this.store.settings().installCardDismissedAt === null,
  );

  constructor() {
    if (typeof window === 'undefined') return;

    const onBeforeInstall = (event: Event): void => {
      event.preventDefault();
      this.deferred.set(event as BeforeInstallPromptEvent);
    };
    const onInstalled = (): void => {
      this.installed.set(true);
      this.deferred.set(null);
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
    if (!promptEvent) return 'unavailable';

    this.deferred.set(null);
    await promptEvent.prompt();
    const { outcome } = await promptEvent.userChoice;
    if (outcome === 'accepted') {
      this.installed.set(true);
    }
    return outcome;
  }

  async dismiss(): Promise<void> {
    await this.store.setSetting('installCardDismissedAt', this.clock.now().toISOString());
  }
}
