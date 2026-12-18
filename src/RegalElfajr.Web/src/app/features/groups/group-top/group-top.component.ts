import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { daysLabel } from '../../../core/dates';
import type { Leaderboard, LeaderboardItem } from '../../../core/models';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

@Component({
  selector: 'app-group-top',
  imports: [ArDigitsPipe, RouterLink],
  templateUrl: './group-top.component.html',
  styleUrl: './group-top.component.scss',
})
export class GroupTopComponent {
  readonly board = input<Leaderboard | null>(null);
  readonly monthName = input.required<string>();
  readonly groupId = input.required<string>();
  readonly myName = input<string>('');

  protected readonly topThree = computed(() => (this.board()?.items ?? []).slice(0, 3));
  protected readonly showExtraMe = computed(() => {
    const b = this.board();
    return Boolean(b && b.me !== null && !this.topThree().some(i => i.isMe));
  });

  protected nameOf(item: LeaderboardItem): string {
    const base = item.displayName ?? 'أخ من رجال الفجر';
    return item.isMe ? `${base} (إنت)` : base;
  }

  protected daysText(days: number): string {
    return daysLabel(days);
  }
}
