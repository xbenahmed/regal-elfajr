import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ClockService } from '../../../core/clock.service';
import { PrayerValue } from '../../../core/habits';
import { PrayerTimesService, formatClock } from '../../../core/prayer-times.service';
import { sacred } from '../../../core/sacred-texts';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { TodayData } from '../today-data';

/** The card is about today, or about yesterday when the user logs a Fajr they forgot. */
type FajrMode = 'today' | 'yesterday';

/** Gentle confirmation shown under the choices (copy from the design brief). */
const FEEDBACK: Record<PrayerValue, string> = {
  [PrayerValue.Mosque]: 'تقبّل الله منك — سجّلناها في المسجد',
  [PrayerValue.Home]: 'تقبّل الله منك — سجّلناها في البيت',
  [PrayerValue.Missed]: 'ولا يهمك، ربنا يعوّضك — وبكرة فرصة جديدة',
};

/** Fajr check-in: mosque, home or missed. Saves to the device first; a mosque tap today goes on to /accepted. */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-fajr-card',
  styleUrl: './fajr-card.component.scss',
  templateUrl: './fajr-card.component.html',
})
export class FajrCardComponent {
  private readonly data = inject(TodayData);
  private readonly clock = inject(ClockService);
  private readonly prayerTimes = inject(PrayerTimesService);
  private readonly router = inject(Router);

  protected readonly PrayerValue = PrayerValue;
  protected readonly verse = sacred('verse-isra-78');

  protected readonly mode = signal<FajrMode>('today');
  protected readonly feedback = signal('');
  protected readonly expanded = signal(false);

  private readonly date = computed(() => (this.mode() === 'today' ? this.data.today() : this.data.yesterday()));
  /** The Fajr value for the day shown, or undefined when nothing is logged. */
  protected readonly current = computed(() => this.data.value('fajr', this.date()));
  protected readonly collapsed = computed(() => this.mode() === 'today' && this.current() !== undefined && !this.expanded());
  protected readonly statusLabel = computed(() => {
    switch (this.current()) {
      case PrayerValue.Mosque:
        return 'في المسجد';
      case PrayerValue.Home:
        return 'في البيت';
      case PrayerValue.Missed:
        return 'فاتتني';
      default:
        return '';
    }
  });
  protected readonly yesterdayMissing = computed(
    () => this.data.ready() && this.data.value('fajr', this.data.yesterday()) === undefined,
  );
  protected readonly fajrTime = computed(() => formatClock(this.prayerTimes.today().fajr));
  /** Today's Fajr has not started yet: the choices stay locked. */
  protected readonly beforeFajr = computed(
    () => this.mode() === 'today' && this.clock.now().getTime() < this.prayerTimes.today().fajr.getTime(),
  );
  protected readonly question = computed(() => (this.mode() === 'today' ? 'صلّيت الفجر النهارده؟' : 'صلّيت فجر امبارح؟'));

  protected setMode(mode: FajrMode): void {
    this.mode.set(mode);
    this.expanded.set(true);
    this.feedback.set('');
  }

  protected toggleExpand(): void {
    this.expanded.update(v => !v);
  }

  protected async choose(value: PrayerValue): Promise<void> {
    const mode = this.mode();
    await this.data.set('fajr', value, this.date());
    this.expanded.set(false);
    if (value === PrayerValue.Mosque && mode === 'today') {
      await this.router.navigate(['/accepted']);
      return;
    }
    this.feedback.set(FEEDBACK[value]);
  }
}
