import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ClockService } from '../../../core/clock.service';
import { dayOfWeek } from '../../../core/dates';
import { HabitKey, PRAYER_KEYS, PRAYER_LABELS, PrayerKey, PrayerValue, pagesLabel } from '../../../core/habits';
import { HIJRI_MONTHS, HijriService } from '../../../core/hijri.service';
import { PrayerTimesService, formatClock } from '../../../core/prayer-times.service';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { StarIconComponent } from '../../../shared/star-icon/star-icon.component';
import { TodayData } from '../today-data';

const FAST_MON = 'صيام الاثنين';
const FAST_THU = 'صيام الخميس';

/** The 13th, 14th and 15th of the Hijri month. */
const WHITE_DAYS: readonly number[] = [13, 14, 15];

/** The fasting row for today: an action on Mon/Thu, a reminder for tomorrow on Sun/Wed after Maghrib. */
interface FastRow {
  title: string;
  /** False for the reminder: no button and not counted in «خلّصت». */
  today: boolean;
}

/** One tap on a prayer chip: not logged → Mosque → Home → Missed → Mosque … */
function nextPrayerValue(current: number | undefined): number {
  switch (current) {
    case PrayerValue.Mosque:
      return PrayerValue.Home;
    case PrayerValue.Home:
      return PrayerValue.Missed;
    default:
      return PrayerValue.Mosque;
  }
}

function prayerStateLabel(value: number | undefined): string {
  switch (value) {
    case PrayerValue.Mosque:
      return 'في المسجد';
    case PrayerValue.Home:
      return 'في البيت';
    case PrayerValue.Missed:
      return 'فاتتني';
    default:
      return 'مش متسجّلة';
  }
}

/** «وِردك النهارده»: the day's checklist. Only rows whose habit is enabled are shown. */
@Component({
  imports: [RouterLink, ArDigitsPipe, StarIconComponent],
  selector: 'app-wird-list',
  styleUrl: './wird-list.component.scss',
  templateUrl: './wird-list.component.html',
})
export class WirdListComponent {
  protected readonly data = inject(TodayData);
  private readonly clock = inject(ClockService);
  private readonly prayer = inject(PrayerTimesService);
  private readonly hijri = inject(HijriService);

  protected readonly prayerKeys = PRAYER_KEYS;
  protected readonly prayerLabels = PRAYER_LABELS;

  protected readonly goal = computed(() => this.data.settings().quranGoal);
  protected readonly goalLabel = computed(() => pagesLabel(this.goal()));
  protected readonly pages = computed(() => this.data.value('quran') ?? 0);
  protected readonly progress = computed(() =>
    this.goal() > 0 ? Math.min(this.pages() / this.goal(), 1) * 100 : 0,
  );

  protected readonly showAm = computed(() => this.data.enabled().has('azkar_am'));
  protected readonly showQuran = computed(() => this.data.enabled().has('quran'));
  protected readonly showPrayers = computed(() => this.data.enabled().has('dhuhr'));
  protected readonly showPm = computed(() => this.data.enabled().has('azkar_pm'));
  protected readonly showWhite = computed(
    () => this.data.enabled().has('fast_white') && WHITE_DAYS.includes(this.hijri.today().day),
  );

  protected readonly fast = computed<FastRow | null>(() => {
    if (!this.data.enabled().has('fast_mon_thu')) {
      return null;
    }
    const day = dayOfWeek(this.data.today());
    if (day === 1 || day === 4) {
      return { title: day === 1 ? FAST_MON : FAST_THU, today: true };
    }
    // Sunday and Wednesday: after Maghrib, remind about tomorrow's fast.
    if ((day === 0 || day === 3) && this.clock.now().getTime() >= this.prayer.today().maghrib.getTime()) {
      return { title: day === 0 ? FAST_MON : FAST_THU, today: false };
    }
    return null;
  });

  protected readonly hasRows = computed(
    () =>
      this.showAm() || this.showQuran() || this.showPrayers() || this.showPm() || this.fast() !== null || this.showWhite(),
  );

  protected readonly asrClock = computed(() => formatClock(this.prayer.today().asr));
  protected readonly asrReached = computed(() => this.clock.now().getTime() >= this.prayer.today().asr.getTime());

  protected readonly hijriDay = computed(() => this.hijri.today().day);
  protected readonly hijriMonth = computed(() => HIJRI_MONTHS[this.hijri.today().month - 1]);

  protected readonly amDone = computed(() => this.isChecked('azkar_am'));
  protected readonly pmDone = computed(() => this.isChecked('azkar_pm'));
  protected readonly fastDone = computed(() => this.isChecked('fast_mon_thu'));
  protected readonly whiteDone = computed(() => this.isChecked('fast_white'));

  /** Done flags of the rows that have an action today (the reminder row is not one). */
  private readonly actions = computed<boolean[]>(() => {
    const done: boolean[] = [];
    if (this.showAm()) {
      done.push(this.amDone());
    }
    if (this.showQuran()) {
      done.push(this.pages() >= this.goal());
    }
    if (this.showPrayers()) {
      done.push(PRAYER_KEYS.every(key => (this.data.value(key) ?? 0) >= PrayerValue.Home));
    }
    if (this.showPm()) {
      done.push(this.pmDone());
    }
    if (this.fast()?.today) {
      done.push(this.fastDone());
    }
    if (this.showWhite()) {
      done.push(this.whiteDone());
    }
    return done;
  });

  protected readonly doneCount = computed(() => this.actions().filter(Boolean).length);
  protected readonly totalCount = computed(() => this.actions().length);

  /** A prayer chip is tappable once that prayer's time today has come. */
  protected reached(key: PrayerKey): boolean {
    return this.prayer.today()[key].getTime() <= this.clock.now().getTime();
  }

  protected stateOf(key: PrayerKey): string {
    return prayerStateLabel(this.data.value(key));
  }

  protected prayerAria(key: PrayerKey): string {
    return `${PRAYER_LABELS[key]}: ${this.stateOf(key)}`;
  }

  /** CSS state class of a prayer chip. Fajr with nothing logged gets the dashed «open» look. */
  protected chipKind(key: PrayerKey): string {
    switch (this.data.value(key)) {
      case PrayerValue.Mosque:
        return 'mosque';
      case PrayerValue.Home:
        return 'home';
      case PrayerValue.Missed:
        return 'missed';
      default:
        return key === 'fajr' ? 'open' : '';
    }
  }

  protected cyclePrayer(key: PrayerKey): void {
    void this.data.set(key, nextPrayerValue(this.data.value(key)));
  }

  protected toggle(habit: HabitKey): void {
    void this.data.set(habit, this.isChecked(habit) ? 0 : 1);
  }

  protected adjustPages(delta: number): void {
    void this.data.set('quran', Math.max(this.pages() + delta, 0));
  }

  private isChecked(habit: HabitKey): boolean {
    return (this.data.value(habit) ?? 0) >= 1;
  }
}
