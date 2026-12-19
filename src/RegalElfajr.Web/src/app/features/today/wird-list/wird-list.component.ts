import { Component, computed, inject, signal } from '@angular/core';
import { ClockService } from '../../../core/clock.service';
import { dayOfWeek } from '../../../core/dates';
import { HabitKey, PRAYER_KEYS, PRAYER_LABELS, PrayerKey, PrayerValue, pagesLabel } from '../../../core/habits';
import { HIJRI_MONTHS, HijriService } from '../../../core/hijri.service';
import { PrayerTimesService, formatClock } from '../../../core/prayer-times.service';
import { userTimeZone } from '../../../core/time-zone';
import { ToastService } from '../../../core/toast.service';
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

/** «وِردك النهارده»: whole-row tap checklist, 5-prayer bottom sheet, and fixed Quran stepper with quick-pick sheet. */
@Component({
  imports: [ArDigitsPipe, StarIconComponent],
  selector: 'app-wird-list',
  styleUrl: './wird-list.component.scss',
  templateUrl: './wird-list.component.html',
})
export class WirdListComponent {
  protected readonly data = inject(TodayData);
  private readonly clock = inject(ClockService);
  private readonly prayer = inject(PrayerTimesService);
  private readonly hijri = inject(HijriService);
  private readonly toast = inject(ToastService);

  protected readonly PrayerValue = PrayerValue;
  protected readonly prayerKeys = PRAYER_KEYS;
  protected readonly prayerLabels = PRAYER_LABELS;

  protected readonly activePrayer = signal<PrayerKey | null>(null);
  protected readonly quranSheetOpen = signal(false);

  protected readonly goal = computed(() => this.data.settings().quranGoal);
  protected readonly goalLabel = computed(() => pagesLabel(this.goal()));
  protected readonly pages = computed(() => this.data.value('quran') ?? 0);
  protected readonly progress = computed(() =>
    this.goal() > 0 ? Math.min(this.pages() / this.goal(), 1) * 100 : 0,
  );

  protected readonly quranQuickPicks = computed(() => {
    const base = new Set<number>([0, 1, 2, 4, 5, 10, 20, this.goal()]);
    return [...base].filter(n => n >= 0).sort((a, b) => a - b);
  });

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
    if ((day === 0 || day === 3) && this.clock.now().getTime() >= this.prayer.today().maghrib.getTime()) {
      return { title: day === 0 ? FAST_MON : FAST_THU, today: false };
    }
    return null;
  });

  protected readonly hasRows = computed(
    () =>
      this.showAm() || this.showQuran() || this.showPrayers() || this.showPm() || this.fast() !== null || this.showWhite(),
  );

  protected readonly asrClock = computed(() => formatClock(this.prayer.today().asr, userTimeZone()));
  protected readonly asrReached = computed(() => this.clock.now().getTime() >= this.prayer.today().asr.getTime());

  protected readonly hijriDay = computed(() => this.hijri.today().day);
  protected readonly hijriMonth = computed(() => HIJRI_MONTHS[this.hijri.today().month - 1]);

  protected readonly amDone = computed(() => this.isChecked('azkar_am'));
  protected readonly pmDone = computed(() => this.isChecked('azkar_pm'));
  protected readonly fastDone = computed(() => this.isChecked('fast_mon_thu'));
  protected readonly whiteDone = computed(() => this.isChecked('fast_white'));

  private readonly actions = computed<boolean[]>(() => {
    const done: boolean[] = [];
    if (this.showAm()) done.push(this.amDone());
    if (this.showQuran()) done.push(this.pages() >= this.goal());
    if (this.showPrayers()) done.push(PRAYER_KEYS.every(key => (this.data.value(key) ?? 0) >= PrayerValue.Home));
    if (this.showPm()) done.push(this.pmDone());
    if (this.fast()?.today) done.push(this.fastDone());
    if (this.showWhite()) done.push(this.whiteDone());
    return done;
  });

  protected readonly doneCount = computed(() => this.actions().filter(Boolean).length);
  protected readonly totalCount = computed(() => this.actions().length);

  protected reached(key: PrayerKey): boolean {
    return this.prayer.today()[key].getTime() <= this.clock.now().getTime();
  }

  protected stateOf(key: PrayerKey): string {
    return prayerStateLabel(this.data.value(key));
  }

  protected prayerAria(key: PrayerKey): string {
    return `${PRAYER_LABELS[key]}: ${this.stateOf(key)}`;
  }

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

  protected onPrayerTap(key: PrayerKey): void {
    if (!this.reached(key)) {
      const t = formatClock(this.prayer.today()[key], userTimeZone());
      this.toast.show(`${PRAYER_LABELS[key]} بيأذّن الساعة ${t.text} ${t.period}`, 3000);
      return;
    }
    this.activePrayer.set(key);
  }

  protected async pickPrayerValue(value: number): Promise<void> {
    const key = this.activePrayer();
    this.activePrayer.set(null);
    if (!key) return;
    await this.data.set(key, value);
  }

  protected closePrayerSheet(): void {
    this.activePrayer.set(null);
  }

  protected openQuranSheet(): void {
    this.quranSheetOpen.set(true);
  }

  protected closeQuranSheet(): void {
    this.quranSheetOpen.set(false);
  }

  protected async setPages(value: number): Promise<void> {
    this.quranSheetOpen.set(false);
    await this.data.set('quran', Math.max(0, value));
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
