import { Component, computed, input, output } from '@angular/core';
import { GROUP_KIND_LABELS } from '../../../../core/group-kinds';
import { ArDigitsPipe } from '../../../../shared/ar-digits.pipe';
import type { AdminGroup } from '../../admin.models';

/** One group card on «المجموعات والأدمنز» and «مجموعاتي» (design admin-groups.html lines 53–60). */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-admin-group-card',
  styleUrl: './admin-group-card.component.scss',
  templateUrl: './admin-group-card.component.html',
})
export class AdminGroupCardComponent {
  readonly group = input.required<AdminGroup>();
  /** The Hijri month name for the mosque-rate line, e.g. «رجب». */
  readonly month = input.required<string>();
  /** Super admin: «إدارة المجموعة». Admin: «كود جديد». */
  readonly canManage = input(false);

  readonly manage = output<AdminGroup>();
  readonly regenerate = output<AdminGroup>();

  protected readonly kindLabel = computed(() => GROUP_KIND_LABELS[this.group().kind]);
  protected readonly adminNames = computed(() => this.group().admins.map(admin => admin.displayName).join('، '));
}
