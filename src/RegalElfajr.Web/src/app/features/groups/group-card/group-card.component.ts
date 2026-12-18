import { Component, computed, input } from '@angular/core';
import { GROUP_KIND_LABELS } from '../../../core/group-kinds';
import type { MyGroup } from '../../../core/models';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

/** «مجموعتي»: one group's card (plan M3 Task 15). Aggregates only; the consent line says what the admin sees. */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-group-card',
  styleUrl: './group-card.component.scss',
  templateUrl: './group-card.component.html',
})
export class GroupCardComponent {
  readonly group = input.required<MyGroup>();

  protected readonly kindLabel = computed(() => GROUP_KIND_LABELS[this.group().kind]);
  protected readonly adminNames = computed(() => this.group().admins.join('، '));
  /** Share of members who prayed Fajr at the mosque today, as a bar width in percent. */
  protected readonly percent = computed(() => {
    const { fajrMosqueToday, memberCount } = this.group();
    return memberCount > 0 ? Math.min(100, (fajrMosqueToday / memberCount) * 100) : 0;
  });
}
