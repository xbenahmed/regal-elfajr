import { Component, computed, input, output } from '@angular/core';
import { ArDigitsPipe } from '../../../../shared/ar-digits.pipe';
import type { InactiveResponse, InactiveRow } from '../../admin.models';
import { avatarFor } from '../overview-format';

/** How many people the card lists; the footer button still covers everyone. */
const LISTED = 5;

/** «محتاجين تشجيع»: members who have not logged for 3 days or more. */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-inactive-card',
  styleUrl: './inactive-card.component.scss',
  templateUrl: './inactive-card.component.html',
})
export class InactiveCardComponent {
  readonly inactive = input.required<InactiveResponse>();
  /** «ابعت رسالة» on one row. */
  readonly message = output<InactiveRow>();
  /** «ابعت تشجيع لكل الـ{n}». */
  readonly encourageAll = output<void>();

  protected readonly rows = computed(() => this.inactive().items.slice(0, LISTED));
  protected readonly avatarFor = avatarFor;
}
