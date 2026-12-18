import { Component, computed, input } from '@angular/core';
import { avatarBackground, type AvatarKey } from '../../../core/avatars';
import { daysLabel } from '../../../core/dates';
import type { LeaderboardItem, MyStanding } from '../../../core/models';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

@Component({
  selector: 'app-rank-list',
  imports: [ArDigitsPipe],
  templateUrl: './rank-list.component.html',
  styleUrl: './rank-list.component.scss',
})
export class RankListComponent {
  readonly items = input.required<readonly LeaderboardItem[]>();
  readonly me = input<MyStanding | null>(null);
  readonly myName = input<string>('');
  readonly fromRank = input<number>(4);
  readonly pinnedMe = input<boolean>(false);

  protected readonly visibleItems = computed(() =>
    this.items().filter(i => i.rank >= this.fromRank()),
  );

  protected readonly initial = computed(() => {
    const trimmed = this.myName().trim();
    return trimmed ? [...trimmed][0] : 'أ';
  });

  protected bgOf(key: string | null): string {
    return key ? avatarBackground(key as AvatarKey) : 'var(--av5)';
  }

  protected nameOf(item: LeaderboardItem): string {
    return item.displayName ?? 'صديق من رجال الفجر';
  }

  protected daysText(days: number): string {
    return daysLabel(days);
  }
}
