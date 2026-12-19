import { Component, computed, inject, signal } from '@angular/core';
import { ClockService } from '../../core/clock.service';
import { daysLabel, formatGregorianShort } from '../../core/dates';
import { HabitKey, pagesLabel } from '../../core/habits';
import { HIJRI_MONTHS, HijriService, shiftHijriMonth } from '../../core/hijri.service';
import { LocalStore } from '../../core/local-store.service';
import { DayStat, FajrState, StatsService } from '../../core/stats.service';
import { ArDigitsPipe } from '../../shared/ar-digits.pipe';
import { RosetteComponent } from '../../shared/rosette/rosette.component';
import { StarIconComponent } from '../../shared/star-icon/star-icon.component';
import { ThemeToggleComponent } from '../../shared/theme-toggle/theme-toggle.component';
import { MonthCalendarComponent } from './month-calendar/month-calendar.component';

/** The «باقي الورد» bars, in the design's order. Shown only when enabled and the month has days for them. */
const WIRD_ROWS: readonly { key: HabitKey; label: (quranGoal: number) => string }[] = [
  { key: 'azkar_am', label: () => 'أذكار الصباح' },
  { key: 'azkar_pm', label: () => 'أذكار المساء' },
  { key: 'quran', label: goal => `وِرد القرآن (هدف ${pagesLabel(goal)})` },
  { key: 'fast_mon_thu', label: () => 'صيام الاثنين والخميس' },
  { key: 'fast_white', label: () => 'الأيام البيض' },
];

const FAJR_LABEL: Record<FajrState, string> = {
  mosque: 'في المسجد',
  home: 'في البيت',
  missed: 'فاتتني',
  none: 'مش متسجّل',
  future: 'يوم قادم',
};

const PRAYER_VALUE_LABEL: Record<number, string> = {
  2: 'في المسجد',
  1: 'في البيت',
  0: 'فاتتني',
};

const HABIT_NAMES: Record<HabitKey, string> = {
  fajr: 'صلاة الفجر',
  dhuhr: 'صلاة الظهر',
  asr: 'صلاة العصر',
  maghrib: 'صلاة المغرب',
  isha: 'صلاة العشاء',
  azkar_am: 'أذكار الصباح',
  azkar_pm: 'أذكار المساء',
  quran: 'وِرد القرآن',
  fast_mon_thu: 'صيام الاثنين والخميس',
  fast_white: 'الأيام البيض',
  fast_ramadan: 'صيام رمضان',
};

/** «تقدّمي»: the Fajr calendar of one Hijri month, its stats, the streak and the wird bars. */
@Component({
  imports: [ArDigitsPipe, RosetteComponent, StarIconComponent, ThemeToggleComponent, MonthCalendarComponent],
  selector: 'app-progress',
  styleUrl: './progress.component.scss',
  templateUrl: './progress.component.html',
})
export class ProgressComponent {
  private readonly clock = inject(ClockService);
  private readonly hijri = inject(HijriService);
  private readonly store = inject(LocalStore);
  private readonly statsService = inject(StatsService);

  protected readonly today = this.clock.today;

  /** The Hijri month on screen; starts at today's Hijri month. */
  private readonly start = this.hijri.today();
  protected readonly month = signal({ year: this.start.year, month: this.start.month });

  /** The tabs أسبوع and سنة are not built yet; tapping them only shows «قريبًا». */
  protected readonly comingSoon = signal(false);

  /** Currently inspected day in the calendar bottom sheet. */
  protected readonly selectedDay = signal<DayStat | null>(null);

  private readonly monthLogs = this.store.watchLogs(() => this.range());

  protected readonly selectedDayDetails = computed(() => {
    const day = this.selectedDay();
    if (!day) {
      return null;
    }
    const rows = (this.monthLogs() ?? [])
      .filter(l => l.date === day.date)
      .map(l => {
        if (l.habitKey === 'fajr' || l.habitKey === 'dhuhr' || l.habitKey === 'asr' || l.habitKey === 'maghrib' || l.habitKey === 'isha') {
          return { label: HABIT_NAMES[l.habitKey], value: PRAYER_VALUE_LABEL[l.value] ?? '—' };
        }
        if (l.habitKey === 'quran') {
          return { label: HABIT_NAMES.quran, value: pagesLabel(l.value) };
        }
        return { label: HABIT_NAMES[l.habitKey], value: l.value === 1 ? 'تمّ' : 'لم يتم' };
      });
    return {
      title: `${day.hijriDay} ${this.monthName()}`,
      gregorian: formatGregorianShort(day.date),
      fajrLabel: FAJR_LABEL[day.fajr],
      fajrState: day.fajr,
      rows,
    };
  });

  protected readonly title = computed(() => {
    const m = this.month();
    return `${HIJRI_MONTHS[m.month - 1]} ${m.year}`;
  });

  protected readonly monthName = computed(() => HIJRI_MONTHS[this.month().month - 1]);

  private readonly range = computed(() => {
    const m = this.month();
    return this.hijri.monthRange(m.year, m.month);
  });

  protected readonly rangeLabel = computed(() => {
    const r = this.range();
    return `${formatGregorianShort(r.from)} – ${formatGregorianShort(r.to)}`;
  });

  /** True on the current Hijri month (or later): the «next» button is disabled. */
  protected readonly atLatestMonth = computed(() => {
    const t = this.hijri.today();
    const m = this.month();
    return m.year * 12 + m.month >= t.year * 12 + t.month;
  });

  protected readonly monthStats = computed(() => {
    const m = this.month();
    return this.statsService.monthStats(m.year, m.month);
  });

  private readonly previousStats = computed(() => {
    const m = this.month();
    const p = shiftHijriMonth(m.year, m.month, -1);
    return this.statsService.monthStats(p.year, p.month);
  });

  protected readonly percentLabel = computed(() => `${this.monthStats().mosquePercent}٪`);
  protected readonly currentStreak = computed(() => this.statsService.currentStreak());
  protected readonly bestStreak = computed(() => this.statsService.bestStreak());

  protected readonly streakTitle = computed(() => {
    const n = this.statsService.currentStreak();
    return n === 0 ? 'السلسلة الحالية: لسه هتبدأ' : `السلسلة الحالية ${daysLabel(n)}`;
  });

  protected readonly streakSub = computed(() => {
    const best = `أطول سلسلة ليك: ${daysLabel(this.statsService.bestStreak())}`;
    const diff = this.monthStats().fajr.mosque - this.previousStats().fajr.mosque;
    return diff > 0 ? `${best} · الشهر ده أحسن من اللي قبله بـ${daysLabel(diff)}` : best;
  });

  protected readonly wirdRows = computed(() => {
    const { enabledHabits, quranGoal } = this.store.settings();
    const enabled = new Set<HabitKey>(enabledHabits);
    const tallies = this.monthStats().habits;
    return WIRD_ROWS.filter(row => enabled.has(row.key) && tallies[row.key].total > 0).map(row => {
      const { done, total } = tallies[row.key];
      return {
        key: row.key,
        label: row.label(quranGoal),
        done,
        total,
        count: `${done} من ${total}`,
        percent: (done / total) * 100,
      };
    });
  });

  protected openDay(day: DayStat): void {
    this.selectedDay.set(day);
  }

  protected closeDay(): void {
    this.selectedDay.set(null);
  }

  protected shift(by: number): void {
    if (by > 0 && this.atLatestMonth()) {
      return;
    }
    const m = this.month();
    this.month.set(shiftHijriMonth(m.year, m.month, by));
  }
}
