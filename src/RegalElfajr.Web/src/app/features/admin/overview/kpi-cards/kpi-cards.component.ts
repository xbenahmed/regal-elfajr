import { Component, computed, input } from '@angular/core';
import { ArDigitsPipe } from '../../../../shared/ar-digits.pipe';
import type { Overview } from '../../admin.models';
import { percentOf } from '../overview-format';

/** The four KPI cards at the top of «نظرة عامة». */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-kpi-cards',
  styleUrl: './kpi-cards.component.scss',
  templateUrl: './kpi-cards.component.html',
})
export class KpiCardsComponent {
  readonly overview = input.required<Overview>();
  /** The current Hijri month name, e.g. «رجب». */
  readonly monthName = input.required<string>();

  /** Share of the 7-day active users who fasted at the mosque today. */
  protected readonly fajrShare = computed(() => percentOf(this.overview().fajrMosqueToday, this.overview().activeUsers7d));
  /** Share of all users who were active in the last 7 days. */
  protected readonly activeShare = computed(() => percentOf(this.overview().activeUsers7d, this.overview().totalUsers));
  protected readonly rateText = computed(() => {
    const rate = this.overview().mosqueRate;
    return rate === null ? '—' : `${Math.round(rate * 100)}٪`;
  });
}
