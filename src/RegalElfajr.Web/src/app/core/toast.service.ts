import { Injectable, signal } from '@angular/core';

const DEFAULT_DURATION_MS = 4500;

export interface ToastAction {
  label: string;
  onAction: () => void;
}

/** App-wide transient status/error toast, rendered once by `<app-toast />` in the root shell. */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly text = signal<string | null>(null);
  private readonly actionSignal = signal<ToastAction | null>(null);
  private timer: ReturnType<typeof setTimeout> | undefined;

  readonly message = this.text.asReadonly();
  readonly action = this.actionSignal.asReadonly();

  show(message: string, durationMs = DEFAULT_DURATION_MS, action: ToastAction | null = null): void {
    clearTimeout(this.timer);
    this.text.set(message);
    this.actionSignal.set(action);
    if (durationMs > 0) {
      this.timer = setTimeout(() => this.dismiss(), durationMs);
    }
  }

  triggerAction(): void {
    const act = this.actionSignal();
    this.dismiss();
    act?.onAction();
  }

  dismiss(): void {
    clearTimeout(this.timer);
    this.timer = undefined;
    this.text.set(null);
    this.actionSignal.set(null);
  }
}
