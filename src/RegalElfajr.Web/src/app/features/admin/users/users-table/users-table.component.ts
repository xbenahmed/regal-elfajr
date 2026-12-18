import { Component, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ArDigitsPipe } from '../../../../shared/ar-digits.pipe';
import { AVATAR_KEYS, avatarBackground } from '../../../../core/avatars';
import type { AvatarKey } from '../../../../core/avatars';
import type { DateKey } from '../../../../core/dates';
import { governorateById } from '../../../../core/governorates';
import { relativeDay } from '../../../../core/relative-day';
import { AdminScopeStore } from '../../admin-scope.store';
import type { AdminUserRow } from '../../admin.models';

/** The admin users table (Appendix A «Users table»). «رسالة» emits the row; the page opens the compose dialog. */
@Component({
  imports: [ArDigitsPipe, RouterLink],
  selector: 'app-users-table',
  styleUrl: './users-table.component.scss',
  templateUrl: './users-table.component.html',
})
export class UsersTableComponent {
  readonly rows = input<AdminUserRow[]>([]);
  readonly showEmail = input(false);
  readonly message = output<AdminUserRow>();

  protected readonly store = inject(AdminScopeStore);

  /** An unknown or missing avatar key falls back to the first colour. */
  protected avatar(key: string): string {
    const known = (AVATAR_KEYS as readonly string[]).includes(key);
    return avatarBackground(known ? (key as AvatarKey) : 'av1');
  }

  protected governorate(id: string | null): string {
    return governorateById(id)?.name ?? '—';
  }

  protected lastLog(date: DateKey | null): string {
    return date ? relativeDay(date, this.store.today()) : '—';
  }
}
