import { Injectable, inject } from '@angular/core';
import { LocalStore } from './local-store.service';

/** Subtle Android vibration feedback for key taps. Silently no-ops when unsupported, disabled, or reduced-motion. */
@Injectable({ providedIn: 'root' })
export class HapticsService {
  private readonly store = inject(LocalStore);

  readonly supported = typeof navigator !== 'undefined' && typeof navigator.vibrate === 'function';

  tap(): void {
    this.pulse(10);
  }

  confirm(): void {
    this.pulse([15, 30, 15]);
  }

  complete(): void {
    this.pulse([20, 40, 20, 40, 40]);
  }

  private pulse(pattern: number | number[]): void {
    if (!this.supported || this.store.settings().hapticsEnabled === false) {
      return;
    }
    if (typeof window !== 'undefined' && window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) {
      return;
    }
    try {
      navigator.vibrate(pattern);
    } catch {
      // Some browsers reject vibrate outside user gestures.
    }
  }
}
