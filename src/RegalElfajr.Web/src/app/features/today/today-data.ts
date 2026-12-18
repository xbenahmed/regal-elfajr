import { Injectable, computed, inject } from '@angular/core';
import { ClockService } from '../../core/clock.service';
import { DateKey, addDays } from '../../core/dates';
import { HabitKey } from '../../core/habits';
import { LocalStore } from '../../core/local-store.service';

/**
 * Today's and yesterday's logs for the Today screen and its cards. Provided by TodayComponent,
 * so every card reads the same signal. Writes go to the device first (LocalStore), then the UI updates.
 */
@Injectable()
export class TodayData {
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);

  readonly today = this.clock.today;
  readonly yesterday = computed<DateKey>(() => addDays(this.today(), -1));
  readonly settings = this.store.settings;
  readonly enabled = computed(() => new Set<HabitKey>(this.store.settings().enabledHabits));

  private readonly logs = this.store.watchLogs(() => ({ from: this.yesterday(), to: this.today() }));
  /** False until the logs are first read from the device. */
  readonly ready = computed(() => this.logs() !== undefined);

  private readonly byDay = computed(() => {
    const map = new Map<DateKey, Partial<Record<HabitKey, number>>>();
    for (const l of this.logs() ?? []) {
      map.set(l.date, { ...map.get(l.date), [l.habitKey]: l.value });
    }
    return map;
  });

  /** The logged value, or undefined when nothing is logged. Reactive when read in a template/computed. */
  value(habit: HabitKey, date: DateKey = this.today()): number | undefined {
    return this.byDay().get(date)?.[habit];
  }

  /** Saves a log for today (default) or yesterday. */
  set(habit: HabitKey, value: number, date: DateKey = this.today()): Promise<void> {
    return this.store.setLog(date, habit, value);
  }
}
