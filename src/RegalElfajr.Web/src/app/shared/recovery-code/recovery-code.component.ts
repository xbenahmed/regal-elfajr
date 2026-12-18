import { Component, DestroyRef, inject, input, output, signal } from '@angular/core';

@Component({
  selector: 'app-recovery-code',
  styleUrl: './recovery-code.component.scss',
  templateUrl: './recovery-code.component.html',
})
export class RecoveryCodeComponent {
  readonly code = input.required<string>();
  readonly done = output<void>();

  readonly copied = signal(false);
  private resetTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      if (this.resetTimer !== null) clearTimeout(this.resetTimer);
    });
  }

  async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.code());
    } catch {
      return;
    }
    this.copied.set(true);
    if (this.resetTimer !== null) clearTimeout(this.resetTimer);
    this.resetTimer = setTimeout(() => this.copied.set(false), 2000);
  }
}
