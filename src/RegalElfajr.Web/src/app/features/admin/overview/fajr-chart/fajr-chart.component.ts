import { Component, computed, inject, input } from '@angular/core';
import { fromDateKey } from '../../../../core/dates';
import { LocalStore } from '../../../../core/local-store.service';
import { ArDigitsPipe } from '../../../../shared/ar-digits.pipe';
import type { SeriesPoint } from '../../admin.models';

interface Bar {
  date: string;
  value: number;
  height: string;
  label: string;
}

/** «الفجر في المسجد — آخر ٣٠ يوم»: one CSS bar per day, tooltip on hover and focus. */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-fajr-chart',
  styleUrl: './fajr-chart.component.scss',
  templateUrl: './fajr-chart.component.html',
})
export class FajrChartComponent {
  readonly series = input.required<SeriesPoint[]>();

  private readonly store = inject(LocalStore);

  /** Tooltip and tick dates: «١٦ نوفمبر». Follows the digits setting (Arabic-Indic or Latin). */
  private readonly dayFormat = computed(
    () =>
      new Intl.DateTimeFormat('ar-EG', {
        day: 'numeric',
        month: 'short',
        numberingSystem: this.store.settings().digits === 'latn' ? 'latn' : 'arab',
      }),
  );

  protected readonly max = computed(() => Math.max(0, ...this.series().map(p => p.fajrMosque)));
  protected readonly half = computed(() => Math.round(this.max() / 2));
  /** The count of the last day in the series (today). */
  protected readonly latest = computed(() => this.series().at(-1)?.fajrMosque ?? 0);

  protected readonly bars = computed<Bar[]>(() => {
    const max = this.max();
    const format = this.dayFormat();
    return this.series().map(p => ({
      date: p.date,
      value: p.fajrMosque,
      // Height is value ÷ max; with no data at all every bar stays at the CSS minimum.
      height: max > 0 ? `${((p.fajrMosque / max) * 100).toFixed(1)}%` : '0%',
      label: format.format(fromDateKey(p.date)),
    }));
  });

  protected readonly firstLabel = computed(() => this.bars()[0]?.label ?? '');
  protected readonly middleLabel = computed(() => {
    const bars = this.bars();
    return bars[Math.floor(bars.length / 2)]?.label ?? '';
  });
}
