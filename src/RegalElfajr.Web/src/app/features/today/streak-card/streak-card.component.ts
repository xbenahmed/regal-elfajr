import { Component, computed, inject } from '@angular/core';
import { ClockService } from '../../../core/clock.service';
import { DateKey, addDays, daysLabel } from '../../../core/dates';
import { PrayerValue } from '../../../core/habits';
import { StatsService } from '../../../core/stats.service';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

/** The segments show the last seven days, today included. */
const WINDOW_DAYS = 7;

type SegmentState = 'mosque' | 'pending' | 'empty';

interface DaySegment {
  date: DateKey;
  state: SegmentState;
}

function streakTitle(n: number): string {
  if (n === 0) {
    return 'ابدأ سلسلتك من الفجر الجاي';
  }
  if (n === 1) {
    return 'أول يوم — بداية حلوة';
  }
  if (n === 2) {
    return 'يومين متتاليين';
  }
  return n <= 10 ? `${n} أيام متتالية` : `${n} يوم متتالي`;
}

/** Current streak of Fajr-in-the-mosque days, the next badge, and the last seven days as segments (oldest first). */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-streak-card',
  styleUrl: './streak-card.component.scss',
  templateUrl: './streak-card.component.html',
})
export class StreakCardComponent {
  private readonly stats = inject(StatsService);
  private readonly clock = inject(ClockService);

  protected readonly title = computed(() => streakTitle(this.stats.currentStreak()));

  protected readonly subtitle = computed(() => {
    if (this.stats.currentStreak() === 0) {
      return 'كل فجر في المسجد بيزوّد السلسلة';
    }
    const next = this.stats.nextMilestone();
    return next
      ? `فجر في المسجد · باقي ${daysLabel(next.remaining)} على وسام الـ${next.target}`
      : 'فجر في المسجد · ما شاء الله، عدّيت وسام الأربعين';
  });

  protected readonly segments = computed<DaySegment[]>(() => {
    const today = this.clock.today();
    const index = this.stats.index();
    return Array.from({ length: WINDOW_DAYS }, (_, i) => {
      const date = addDays(today, i - (WINDOW_DAYS - 1));
      const fajr = index.get(date)?.fajr;
      const state: SegmentState =
        fajr === PrayerValue.Mosque ? 'mosque' : date === today && fajr === undefined ? 'pending' : 'empty';
      return { date, state };
    });
  });

  protected readonly mosqueDays = computed(() => this.segments().filter(s => s.state === 'mosque').length);
  protected readonly segmentsLabel = computed(
    () => `آخر ${WINDOW_DAYS} أيام: ${this.mosqueDays()} في المسجد`,
  );
}
