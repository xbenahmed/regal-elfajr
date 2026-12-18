import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { inviteLink, inviteMessage } from '../../../core/invite-code';
import type { MyGroup } from '../../../core/models';

/** How long «اتنسخ اللينك» stays on screen. */
const COPIED_MS = 2000;

/** «ادعُ صاحبك للمجموعة» (plan M3 Task 15): the code, and the link shared or copied. */
@Component({
  selector: 'app-invite-card',
  styleUrl: './invite-card.component.scss',
  templateUrl: './invite-card.component.html',
})
export class InviteCardComponent {
  readonly group = input.required<MyGroup>();

  protected readonly copied = signal(false);
  private timer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  /** The native share sheet when the browser has one, otherwise the clipboard. */
  protected async share(): Promise<void> {
    const { name, inviteCode } = this.group();
    const link = inviteLink(inviteCode, window.location.origin);
    if (typeof navigator.share === 'function') {
      try {
        await navigator.share({ title: name, text: inviteMessage(name, link), url: link });
        return;
      } catch (err) {
        if (err instanceof DOMException && err.name === 'AbortError') {
          return;
        }
        // Any other failure: fall through and copy the link instead.
      }
    }
    await this.copy(link);
  }

  private async copy(link: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(link);
    } catch {
      return;
    }
    this.copied.set(true);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.copied.set(false), COPIED_MS);
  }
}
