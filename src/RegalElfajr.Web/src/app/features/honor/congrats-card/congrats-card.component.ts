import { Component, computed, inject, input, output } from '@angular/core';
import { HIJRI_MONTHS, HijriService, formatHijri } from '../../../core/hijri.service';
import type { Honor } from '../../../core/models';
import { sacred } from '../../../core/sacred-texts';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

@Component({
  selector: 'app-congrats-card',
  imports: [ArDigitsPipe],
  templateUrl: './congrats-card.component.html',
  styleUrl: './congrats-card.component.scss',
})
export class CongratsCardComponent {
  private readonly hijri = inject(HijriService);

  readonly honor = input.required<Honor>();
  readonly name = input.required<string>();
  readonly busy = input(false);
  readonly saved = input(false);

  readonly download = output<void>();

  protected readonly duaText = sacred('dua-congrats').text;

  protected readonly sentHijri = computed(() => {
    const key = this.honor().sentAt.slice(0, 10);
    return formatHijri(this.hijri.of(key));
  });

  protected readonly monthName = computed(() => HIJRI_MONTHS[this.honor().hm - 1] ?? '');
}
