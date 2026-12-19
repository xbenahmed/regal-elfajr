import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ClockService } from '../../core/clock.service';
import { HabitKey } from '../../core/habits';
import { LocalStore } from '../../core/local-store.service';
import { Zikr, azkar, sacred } from '../../core/sacred-texts';
import { ToastService } from '../../core/toast.service';
import { ArDigitsPipe } from '../../shared/ar-digits.pipe';
import { StarIconComponent } from '../../shared/star-icon/star-icon.component';
import { zikrSegments } from './azkar-display';

/** Morning or evening azkar: one zikr at a time with a tap counter. Full screen, no bottom nav. */
@Component({
  imports: [RouterLink, ArDigitsPipe, StarIconComponent],
  selector: 'app-azkar',
  styleUrl: './azkar.component.scss',
  templateUrl: './azkar.component.html',
})
export class AzkarComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);
  private readonly toast = inject(ToastService);

  readonly canCopy = typeof navigator !== 'undefined' && typeof navigator.clipboard?.writeText === 'function';

  private readonly period: 'am' | 'pm' = this.route.snapshot.paramMap.get('period') === 'pm' ? 'pm' : 'am';

  readonly habit: HabitKey = this.period === 'pm' ? 'azkar_pm' : 'azkar_am';
  readonly title = this.period === 'pm' ? 'أذكار المساء' : 'أذكار الصباح';
  readonly doneLabel = this.period === 'pm' ? 'خلّصت أذكار المساء النهارده' : 'خلّصت أذكار الصباح النهارده';
  /** Read from docs/content (the accepted-title entry), never typed here. */
  readonly acceptedText = sacred('accepted-title').text;

  readonly items: readonly Zikr[] = azkar(this.period);
  readonly hasItems = this.items.length > 0;

  private readonly logs = this.store.watchLogs(() => ({
    from: this.clock.today(),
    to: this.clock.today(),
  }));
  /** True when today's check for this habit is 1. */
  readonly done = computed(() => (this.logs() ?? []).some(l => l.habitKey === this.habit && l.value === 1));

  private readonly index = signal(0);
  private readonly count = signal(0);
  /** True once the last zikr reached 0 during this visit. */
  readonly finished = signal(false);

  readonly position = computed(() => this.index() + 1);
  readonly current = computed<Zikr | undefined>(() => this.items[this.index()]);
  readonly currentSegments = computed(() => {
    const item = this.current();
    return item ? zikrSegments(item.text) : [];
  });
  readonly remaining = computed(() => Math.max(0, (this.current()?.repeat ?? 0) - this.count()));
  readonly progress = computed(() => {
    if (this.finished()) {
      return 100;
    }
    const zikr = this.current();
    if (!zikr) {
      return 0;
    }
    const inside = zikr.repeat > 0 ? this.count() / zikr.repeat : 0;
    return Math.round(((this.index() + inside) / this.items.length) * 100);
  });

  /** Counts one tap. The last tap of a zikr moves on; the last tap of the last zikr finishes. */
  tap(): void {
    const zikr = this.current();
    if (!zikr || this.finished()) {
      return;
    }
    const next = this.count() + 1;
    if (next < zikr.repeat) {
      this.count.set(next);
    } else if (this.index() + 1 < this.items.length) {
      this.index.update(i => i + 1);
      this.count.set(0);
    } else {
      this.finished.set(true);
      void this.store.setLog(this.clock.today(), this.habit, 1);
    }
  }

  /** Copies the current zikr text and reference without advancing the counter. */
  async copy(event: Event): Promise<void> {
    event.stopPropagation();
    const zikr = this.current();
    if (!zikr || !this.canCopy) {
      return;
    }
    const text = zikr.reference ? `${zikr.text}\n— ${zikr.reference}` : zikr.text;
    try {
      await navigator.clipboard.writeText(text);
      this.toast.show('اتنسخ', 2000);
    } catch {
      this.toast.show('تعذّر النسخ', 2000);
    }
  }

  /** Flips today's check for this habit between 1 and 0. */
  toggle(): Promise<void> {
    return this.store.setLog(this.clock.today(), this.habit, this.done() ? 0 : 1);
  }
}
