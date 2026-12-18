import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ClockService } from '../../core/clock.service';
import { InboxService } from '../../core/inbox.service';
import { LocalStore } from '../../core/local-store.service';
import { relativeDay } from '../../core/relative-day';
import { ArDigitsPipe } from '../../shared/ar-digits.pipe';
import { RosetteComponent } from '../../shared/rosette/rosette.component';

/**
 * «الرسائل»: the messages an admin sent to this member. The cards that were unread when the page opened keep their
 * dot for this visit, even after they are marked read.
 */
@Component({
  imports: [ArDigitsPipe, RosetteComponent, RouterLink],
  selector: 'app-messages',
  styleUrl: './messages.component.scss',
  templateUrl: './messages.component.html',
})
export class MessagesComponent {
  private readonly store = inject(LocalStore);
  private readonly inbox = inject(InboxService);
  private readonly clock = inject(ClockService);

  protected readonly messages = this.inbox.messages;
  /** Ids that were unread when first shown on this visit. */
  protected readonly fresh = signal<ReadonlySet<number>>(new Set<number>());

  constructor() {
    void this.init();
  }

  protected relativeDay(createdAt: string): string {
    return relativeDay(createdAt, this.clock.today());
  }

  private async init(): Promise<void> {
    await this.store.loaded;
    await this.markShown(this.unreadIds());
    await this.inbox.refresh();
    await this.markShown(this.unreadIds());
  }

  private unreadIds(): number[] {
    return this.inbox.messages().filter(m => !m.read).map(m => m.id);
  }

  private async markShown(ids: number[]): Promise<void> {
    if (ids.length === 0) {
      return;
    }
    this.fresh.update(seen => new Set<number>([...seen, ...ids]));
    await this.inbox.markRead(ids);
  }
}
