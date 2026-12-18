import { Injectable, signal } from '@angular/core';

const DEFAULT_DURATION_MS = 4500;

/** App-wide transient status/error toast, rendered once by `<app-toast />` in the root shell. */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly text = signal<string | null>(null);
  private timer: ReturnType<typeof setTimeout> | undefined;

  readonly message = this.text.asReadonly();

  show(message: string, durationMs = DEFAULT_DURATION_MS): void {
    clearTimeout(this.timer);
    this.text.set(message);
    if (durationMs > 0) {
      this.timer = setTimeout(() => this.dismiss(), durationMs);
    }
  }

  dismiss(): void {
    clearTimeout(this.timer);
    this.timer = undefined;
    this.text.set(null);
  }
}
