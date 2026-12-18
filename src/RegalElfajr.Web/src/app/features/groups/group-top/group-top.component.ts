import { Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { authErrorText, httpErrorToAuthError } from '../../../core/auth-errors';
import { daysLabel } from '../../../core/dates';
import { EncouragementService, EncouragementTemplate } from '../../../core/encouragement.service';
import type { Leaderboard, LeaderboardItem } from '../../../core/models';
import { ToastService } from '../../../core/toast.service';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

@Component({
  selector: 'app-group-top',
  imports: [ArDigitsPipe, RouterLink],
  templateUrl: './group-top.component.html',
  styleUrl: './group-top.component.scss',
})
export class GroupTopComponent {
  private readonly encouragement = inject(EncouragementService);
  private readonly toast = inject(ToastService);

  readonly board = input<Leaderboard | null>(null);
  readonly monthName = input.required<string>();
  readonly groupId = input.required<string>();
  readonly myName = input<string>('');

  protected readonly pickerToken = signal<string | null>(null);
  protected readonly pickerName = signal<string>('');
  protected readonly templates = signal<EncouragementTemplate[]>([]);
  protected readonly busy = signal(false);

  protected readonly topThree = computed(() => (this.board()?.items ?? []).slice(0, 3));
  protected readonly showExtraMe = computed(() => {
    const b = this.board();
    return Boolean(b && b.me !== null && !this.topThree().some(i => i.isMe));
  });

  protected nameOf(item: LeaderboardItem): string {
    const base = item.displayName ?? 'صديق من رجال الفجر';
    return item.isMe ? `${base} (إنت)` : base;
  }

  protected daysText(days: number): string {
    return daysLabel(days);
  }

  protected async openEncourage(item: LeaderboardItem): Promise<void> {
    if (!item.recipientToken) return;
    this.pickerToken.set(item.recipientToken);
    this.pickerName.set(this.nameOf(item));
    if (this.templates().length === 0) {
      try {
        this.templates.set(await this.encouragement.templates());
      } catch {
        this.toast.show('تعذر تحميل عبارات التشجيع.');
      }
    }
  }

  protected closePicker(): void {
    this.pickerToken.set(null);
  }

  protected async sendPhrase(templateId: number): Promise<void> {
    const token = this.pickerToken();
    if (!token || this.busy()) return;
    this.busy.set(true);
    try {
      await this.encouragement.send(this.groupId(), token, templateId);
      this.toast.show('وصل تشجيعك بدون اسم.');
      this.pickerToken.set(null);
    } catch (err) {
      this.toast.show(authErrorText(httpErrorToAuthError(err)));
    } finally {
      this.busy.set(false);
    }
  }
}
