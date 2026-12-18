import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ClockService } from '../../core/clock.service';
import { weekdayName } from '../../core/dates';
import { POINTS } from '../../core/habits';
import { HIJRI_MONTHS, HijriService } from '../../core/hijri.service';
import { LocalStore } from '../../core/local-store.service';
import { sacred } from '../../core/sacred-texts';
import { MILESTONES, StatsService } from '../../core/stats.service';
import { ArDigitsPipe } from '../../shared/ar-digits.pipe';

const SHARE_TEXT = 'تعالى نحافظ على صلاة الفجر في المسجد سوا — تحدّي رجال الفجر';

/** «تقبّل الله» screen: shown right after the Fajr check-in in the mosque. Full screen, no bottom nav. */
@Component({
  imports: [RouterLink, ArDigitsPipe],
  selector: 'app-accepted',
  styleUrl: './accepted.component.scss',
  templateUrl: './accepted.component.html',
})
export class AcceptedComponent {
  private readonly clock = inject(ClockService);
  private readonly store = inject(LocalStore);
  private readonly stats = inject(StatsService);
  private readonly hijriService = inject(HijriService);

  protected readonly heading = sacred('accepted-title');
  protected readonly hadith = sacred('hadith-dhimmah');

  protected readonly weekday = computed(() => weekdayName(this.clock.today()));
  protected readonly hijriToday = this.hijriService.today;
  protected readonly hijriMonth = computed(() => HIJRI_MONTHS[this.hijriToday().month - 1]);

  protected readonly streak = this.stats.currentStreak;
  /** Hide the number until the logs are read, so a cold start never flashes 0. */
  protected readonly ready = this.stats.ready;

  /** The progress bar fills up to the last badge (40 days). */
  protected readonly goal = MILESTONES[2];
  protected readonly weekBadge = MILESTONES[0];
  protected readonly twentyBadge = MILESTONES[1];
  protected readonly progress = computed(() => Math.min(this.streak() / this.goal, 1) * 100);

  /** The Fajr check-in is 10 points; every 7th day in a row adds the streak bonus (same rule as StatsService). */
  protected readonly points = computed(() => {
    const streak = this.streak();
    const bonus = streak > 0 && streak % POINTS.fajrStreakBonusEvery === 0 ? POINTS.fajrStreakBonus : 0;
    return POINTS.fajrMosque + bonus;
  });

  /** Morning adhkar are offered as the next step only when the user kept them in the challenges. */
  protected readonly azkarEnabled = computed(() => this.store.settings().enabledHabits.includes('azkar_am'));

  /** True once the link was copied (no native share sheet on this device). */
  protected readonly copied = signal(false);

  /** Decorative 8-point rays: 12 spokes, 30° apart. */
  protected readonly rays = [0, 30, 60, 90, 120, 150, 180, 210, 240, 270, 300, 330];

  protected reached(days: number): boolean {
    return this.streak() >= days;
  }

  /** Native share sheet when available; otherwise copies the app link. */
  protected async invite(): Promise<void> {
    const url = location.origin;
    if (navigator.share) {
      try {
        await navigator.share({ title: 'رجال الفجر', text: SHARE_TEXT, url });
        return;
      } catch (err) {
        if (err instanceof DOMException && err.name === 'AbortError') {
          return;
        }
        // Sharing refused or failed: fall back to copying the link.
      }
    }
    try {
      await navigator.clipboard.writeText(url);
      this.copied.set(true);
    } catch {
      // Clipboard blocked as well: there is nothing else to offer on this device.
    }
  }
}
