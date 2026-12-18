import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ClockService } from '../../core/clock.service';
import { weekdayName } from '../../core/dates';
import { formatHijri, HijriService } from '../../core/hijri.service';
import { governorateById } from '../../core/governorates';
import { LocalStore } from '../../core/local-store.service';
import { formatClock, PrayerTimesService } from '../../core/prayer-times.service';
import { sacred } from '../../core/sacred-texts';
import { ArDigitsPipe } from '../../shared/ar-digits.pipe';
import { CreditComponent } from '../../shared/credit/credit.component';
import { ThemeToggleComponent } from '../../shared/theme-toggle/theme-toggle.component';

@Component({
  imports: [RouterLink, ArDigitsPipe, CreditComponent, ThemeToggleComponent],
  selector: 'app-landing',
  styleUrl: './landing.component.scss',
  templateUrl: './landing.component.html',
})
export class LandingComponent {
  private readonly clock = inject(ClockService);
  private readonly hijri = inject(HijriService);
  private readonly prayer = inject(PrayerTimesService);
  private readonly store = inject(LocalStore);

  protected readonly verse = sacred('verse-nur-37');

  /** «الثلاثاء · ٦ رجب ١٤٤٨ هـ» (digits are localized in the template). */
  protected readonly dateLine = computed(
    () => `${weekdayName(this.clock.today())} · ${formatHijri(this.hijri.today())}`,
  );

  /** The coming Fajr as «٥:١١ ص» (digits are localized in the template). */
  protected readonly fajrTime = computed(() => {
    const t = formatClock(this.prayer.nextFajr());
    return `${t.text} ${t.period}`;
  });

  protected readonly place = computed(() => {
    // Same order as coordinatesFor(): the device location wins over the governorate.
    const s = this.store.settings();
    if (s.lat !== null && s.lng !== null) {
      return 'موقعك الحالي';
    }
    return governorateById(s.governorate)?.name ?? 'القاهرة';
  });

  /** Returning users (finished onboarding) go straight to today's screen. */
  protected readonly startLink = computed(() => (this.store.settings().onboardedAt ? '/today' : '/start'));
}
