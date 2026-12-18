import { Component, computed, input } from '@angular/core';
import { avatarBackground, type AvatarKey } from '../../../core/avatars';
import { daysLabel } from '../../../core/dates';
import type { LeaderboardItem } from '../../../core/models';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

interface PodiumSlot {
  slot: 1 | 2 | 3;
  item: LeaderboardItem;
  bg: string;
  label: string;
  days: string;
}

@Component({
  selector: 'app-podium',
  imports: [ArDigitsPipe],
  templateUrl: './podium.component.html',
  styleUrl: './podium.component.scss',
})
export class PodiumComponent {
  readonly items = input.required<readonly LeaderboardItem[]>();

  protected readonly slots = computed<PodiumSlot[]>(() => {
    const list = this.items();
    const order: readonly { idx: number; slot: 1 | 2 | 3 }[] =
      list.length >= 3
        ? [
            { idx: 1, slot: 2 },
            { idx: 0, slot: 1 },
            { idx: 2, slot: 3 },
          ]
        : list.length === 2
          ? [
              { idx: 1, slot: 2 },
              { idx: 0, slot: 1 },
            ]
          : list.length === 1
            ? [{ idx: 0, slot: 1 }]
            : [];

    return order.map(({ idx, slot }) => {
      const item = list[idx];
      const base = item.displayName ?? 'صديق من رجال الفجر';
      return {
        slot,
        item,
        bg: item.avatarKey ? avatarBackground(item.avatarKey as AvatarKey) : 'var(--av5)',
        label: item.isMe ? `${base} (إنت)` : base,
        days: daysLabel(item.fajrMosqueDays),
      };
    });
  });
}
