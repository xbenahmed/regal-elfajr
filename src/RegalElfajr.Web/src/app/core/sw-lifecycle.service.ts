import { DestroyRef, Injectable, InjectionToken, inject, isDevMode } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { SwUpdate } from '@angular/service-worker';
import { filter } from 'rxjs';
import { ToastService } from './toast.service';

export const SW_IS_DEV_MODE = new InjectionToken<boolean>('SW_IS_DEV_MODE', {
  providedIn: 'root',
  factory: () => isDevMode(),
});

export const SW_NAVIGATE = new InjectionToken<(url: string) => void>('SW_NAVIGATE', {
  providedIn: 'root',
  factory: () => (url: string) => window.location.assign(url),
});

export const SW_CONTAINER = new InjectionToken<Pick<ServiceWorkerContainer, 'getRegistrations'> | null>('SW_CONTAINER', {
  providedIn: 'root',
  factory: () => (typeof navigator !== 'undefined' && 'serviceWorker' in navigator ? navigator.serviceWorker : null),
});

/**
 * Keeps the service worker from serving stale chunks or 504s:
 * - In dev mode (`ng serve`), unregisters any SW left behind by an earlier production run on this origin.
 * - In production, reloads immediately when the SW hits an unrecoverable cache state, and shows an update
 *   toast when a new version is ready so the user chooses when to reload.
 */
@Injectable({ providedIn: 'root' })
export class SwLifecycleService {
  private readonly devMode = inject(SW_IS_DEV_MODE);
  private readonly navigate = inject(SW_NAVIGATE);
  private readonly container = inject(SW_CONTAINER);
  private readonly swUpdate = inject(SwUpdate, { optional: true });
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);

  constructor() {
    if (this.devMode) {
      void this.unregisterStaleInDev();
      return;
    }

    if (!this.swUpdate?.isEnabled) {
      return;
    }

    this.swUpdate.unrecoverable
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.navigate(this.router.url || '/');
      });

    this.swUpdate.versionUpdates
      .pipe(
        filter(event => event.type === 'VERSION_READY'),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => {
        this.toast.show('يوجد تحديث جديد', 0, {
          label: 'تحديث',
          onAction: () => {
            void this.applyUpdate();
          },
        });
      });
  }

  private async applyUpdate(): Promise<void> {
    try {
      await this.swUpdate?.activateUpdate();
    } catch {
      // Fall through to hard reload so the latest assets load from network.
    }
    this.navigate(this.router.url || '/');
  }

  private async unregisterStaleInDev(): Promise<void> {
    if (!this.container) return;
    try {
      const regs = await this.container.getRegistrations();
      await Promise.all(regs.map(r => r.unregister()));
    } catch {
      // Nothing to clear if registration lookup fails.
    }
  }
}
