import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { HIJRI_MONTHS, HijriService, formatHijri, hijriOfKey } from '../../../../core/hijri.service';
import { ArDigitsPipe } from '../../../../shared/ar-digits.pipe';
import type { AdminRanking } from '../../admin.models';

@Component({
  selector: 'app-overview-congrats-card',
  imports: [ArDigitsPipe, RouterLink],
  templateUrl: './congrats-card.component.html',
  styleUrl: './congrats-card.component.scss',
})
export class OverviewCongratsCardComponent {
  private readonly hijri = inject(HijriService);

  readonly ranking = input<AdminRanking | null>(null);
  readonly hint = input(false);
  readonly currentMonthName = input.required<string>();

  protected readonly prevMonthName = computed(() => {
    const r = this.ranking();
    return r ? (HIJRI_MONTHS[r.month.hm - 1] ?? '') : '';
  });

  protected readonly dateLabel = computed(() => {
    const r = this.ranking();
    if (!r) {
      return '';
    }
    const iso = r.month.status === 'final' ? (r.month.finalizedAt ?? r.month.finalizesAt) : r.month.finalizesAt;
    return formatHijri(hijriOfKey(iso.slice(0, 10), this.hijri.offset()));
  });
}
