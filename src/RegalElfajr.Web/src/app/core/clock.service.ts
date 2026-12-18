import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { DateKey, toDateKey } from './dates';

const TICK_MS = 30_000;

/** The current time as a signal, refreshed every 30 s (enough for minute countdowns, cheap on battery). */
@Injectable({ providedIn: 'root' })
export class ClockService {
  private readonly nowState = signal(new Date());
  readonly now = this.nowState.asReadonly();
  /** Today's local date key; changes at midnight. */
  readonly today = computed<DateKey>(() => toDateKey(this.now()));

  constructor() {
    const id = setInterval(() => this.tick(), TICK_MS);
    const onVisible = () => {
      if (document.visibilityState === 'visible') {
        this.tick();
      }
    };
    document.addEventListener('visibilitychange', onVisible);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(id);
      document.removeEventListener('visibilitychange', onVisible);
    });
  }

  /** Refreshes `now` immediately (e.g. after the app comes back to the foreground). */
  tick(): void {
    this.nowState.set(new Date());
  }
}
