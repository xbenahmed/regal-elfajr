import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ClockService } from '../../../core/clock.service';
import { formatGregorianShort, weekdayName } from '../../../core/dates';
import { formatHijri, HijriService } from '../../../core/hijri.service';
import { LocalStore } from '../../../core/local-store.service';
import { DAY_EVENT_LABELS, DAY_EVENTS, formatClock, PrayerTimesService } from '../../../core/prayer-times.service';
import { userTimeZone } from '../../../core/time-zone';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { RosetteComponent } from '../../../shared/rosette/rosette.component';
import { StarIconComponent } from '../../../shared/star-icon/star-icon.component';
import { ThemeToggleComponent } from '../../../shared/theme-toggle/theme-toggle.component';

/** Top of the Today screen: greeting, date, countdown to the next prayer and the day's six times. */
@Component({
  imports: [ArDigitsPipe, RosetteComponent, RouterLink, StarIconComponent, ThemeToggleComponent],
  selector: 'app-today-header',
  styleUrl: './today-header.component.scss',
  templateUrl: './today-header.component.html',
})
export class TodayHeaderComponent {
  private readonly clock = inject(ClockService);
  private readonly hijri = inject(HijriService);
  private readonly prayer = inject(PrayerTimesService);
  private readonly store = inject(LocalStore);

  private readonly name = computed(() => this.store.settings().name.trim());

  /** First letter of the name for the avatar; empty when no name is set (the star shows instead). */
  protected readonly initial = computed(() => this.name().charAt(0));

  /** «السلام عليكم، أحمد» or «السلام عليكم» when no name is set (no time-based greeting). */
  protected readonly greeting = computed(() => (this.name() ? `السلام عليكم، ${this.name()}` : 'السلام عليكم'));

  /** «الثلاثاء ٦ رجب ١٤٤٨ هـ · ١٥ ديسمبر» (digits are localized in the template). */
  protected readonly dateLine = computed(() => {
    const today = this.clock.today();
    return `${weekdayName(today)} ${formatHijri(this.hijri.today())} · ${formatGregorianShort(today)}`;
  });

  /** The next event: its label, the remaining time, the progress in percent and the time it happens. */
  protected readonly countdown = computed(() => {
    const n = this.prayer.nextPrayer();
    const label = DAY_EVENT_LABELS[n.next.key];
    const at = formatClock(n.next.at, userTimeZone());
    const remaining = n.hours > 0 ? `${n.hours} ساعة و${n.minutes} دقايق` : `${n.minutes} دقايق`;
    return {
      label,
      hours: n.hours,
      minutes: n.minutes,
      progress: n.progress * 100,
      at: `${label} ${at.text} ${at.period}`,
      aria: `باقي على ${label}: ${remaining}`,
    };
  });

  /** The day's six times in order; the current period and the next one are marked. */
  protected readonly cells = computed(() => {
    const times = this.prayer.today();
    const { current, next } = this.prayer.nextPrayer();
    const tz = userTimeZone();
    return DAY_EVENTS.map(key => ({
      key,
      label: DAY_EVENT_LABELS[key],
      time: formatClock(times[key], tz).text,
      isCurrent: key === current.key,
      isNext: key === next.key,
    }));
  });
}
