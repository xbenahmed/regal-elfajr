import { Component, DestroyRef, inject, input, signal } from '@angular/core';

/** How long the button says «اتنسخ» after a copy. */
const COPIED_MS = 2000;

/**
 * «كلمة السر المؤقتة»: the one-time password box, shown after a reset (user report) or after a new admin account (Task 21).
 * The password is shown once; «انسخ» copies it and says «اتنسخ» for 2 s.
 */
@Component({
  selector: 'app-temp-password',
  styleUrl: './temp-password.component.scss',
  templateUrl: './temp-password.component.html',
})
export class TempPasswordComponent {
  readonly password = input.required<string>();

  protected readonly copied = signal(false);

  private readonly destroyRef = inject(DestroyRef);
  private timer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => {
      if (this.timer !== null) {
        clearTimeout(this.timer);
      }
    });
  }

  /** On a browser without clipboard access the password is still selectable (user-select: all). */
  protected async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.password());
    } catch {
      return;
    }
    this.copied.set(true);
    if (this.timer !== null) {
      clearTimeout(this.timer);
    }
    this.timer = setTimeout(() => {
      this.copied.set(false);
      this.timer = null;
    }, COPIED_MS);
  }
}
