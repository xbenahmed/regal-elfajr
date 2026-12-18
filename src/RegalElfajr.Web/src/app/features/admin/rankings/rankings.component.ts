import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { map } from 'rxjs';
import { authErrorText, type AuthError } from '../../../core/auth-errors';
import { avatarBackground, type AvatarKey } from '../../../core/avatars';
import { daysLabel } from '../../../core/dates';
import { toArabicDigits } from '../../../core/digits';
import { HIJRI_MONTHS, HijriService, formatHijri, hijriOfKey } from '../../../core/hijri.service';
import { LocalStore } from '../../../core/local-store.service';
import type { MonthRef } from '../../../core/models';
import { currentAndPrevious, defaultMonth } from '../../../core/ranking-months';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { AdminApiService } from '../admin-api.service';
import { AdminScopeStore } from '../admin-scope.store';
import type { AdminRanking, AdminScopeValue } from '../admin.models';
import { ScopeBarComponent } from '../scope-bar/scope-bar.component';
import { HijriOffsetCardComponent } from './hijri-offset-card/hijri-offset-card.component';
import { SendCongratsDialogComponent } from './send-congrats-dialog/send-congrats-dialog.component';

@Component({
  selector: 'app-admin-rankings',
  imports: [ArDigitsPipe, HijriOffsetCardComponent, ScopeBarComponent, SendCongratsDialogComponent],
  templateUrl: './rankings.component.html',
  styleUrl: './rankings.component.scss',
})
export class AdminRankingsComponent {
  private readonly api = inject(AdminApiService);
  protected readonly store = inject(AdminScopeStore);
  private readonly hijri = inject(HijriService);
  private readonly local = inject(LocalStore);
  private readonly route = inject(ActivatedRoute);

  protected readonly errorText = authErrorText;

  private readonly routeMonth = toSignal(
    this.route.queryParamMap.pipe(map(p => p.get('m'))),
    { initialValue: this.route.snapshot.queryParamMap.get('m') },
  );

  protected readonly monthChoice = signal<'current' | 'previous'>(
    this.route.snapshot.queryParamMap.get('m') === 'prev' ? 'previous' : defaultMonth(this.hijri.today()),
  );
  protected readonly pickedGroupId = signal<string>('');
  protected readonly board = signal<AdminRanking | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<AuthError | null>(null);

  protected readonly dialogOpen = signal(false);
  protected readonly sendBusy = signal(false);
  protected readonly sendError = signal<string | null>(null);
  protected readonly sendNotice = signal<string | null>(null);

  private latestSeq = 0;

  protected readonly months = computed(() => currentAndPrevious(this.hijri.today()));
  protected readonly activeMonth = computed<MonthRef>(() =>
    this.monthChoice() === 'previous' ? this.months().previous : this.months().current,
  );

  protected readonly needsGroupSelect = computed(
    () => !this.store.isSuperAdmin() && this.store.scope() === 'all' && (this.store.me()?.groups.length ?? 0) > 0,
  );

  protected readonly effectiveScope = computed<AdminScopeValue | null>(() => {
    const scope = this.store.scope();
    if (scope === 'none') {
      return null;
    }
    if (this.store.isSuperAdmin()) {
      return scope;
    }
    if (scope !== 'all') {
      return scope;
    }
    const groups = this.store.me()?.groups ?? [];
    if (groups.length === 0) {
      return null;
    }
    const chosen = this.pickedGroupId();
    return groups.some(g => g.id === chosen) ? chosen : groups[0].id;
  });

  protected readonly description = computed(() =>
    this.store.isSuperAdmin()
      ? 'أفضل 100 على مستوى التطبيق، أو أوائل أي مجموعة.'
      : 'أوائل مجموعتك. راجعهم وابعتلهم التهنئة.',
  );

  protected readonly pendingCount = computed(
    () => this.board()?.items.filter(r => r.congratsSentAt === null).length ?? 0,
  );

  protected readonly samplePreview = computed<string | null>(() => {
    const b = this.board();
    const first = b?.items.find(r => r.congratsSentAt === null);
    if (!b || !first) {
      return null;
    }
    const monthName = HIJRI_MONTHS[b.month.hm - 1] ?? '';
    const hy = toArabicDigits(String(b.month.hy));
    const rank = toArabicDigits(String(first.rank));
    const days = toArabicDigits(String(first.fajrMosqueDays));
    return b.scope === 'global'
      ? `إنت من أفضل ١٠٠ في «رجال الفجر» في شهر ${monthName} ${hy}: المركز ${rank} بـ${days} يوم فجر في المسجد. تقدر تنزّل شهادة التقدير من «لوحة الشرف». كمّل على كده!`
      : `إنت من أوائل «${b.group?.name ?? ''}» في شهر ${monthName} ${hy}: المركز ${rank} بـ${days} يوم فجر في المسجد. تقدر تنزّل شهادة التقدير من «لوحة الشرف». كمّل على كده!`;
  });

  protected readonly statusChip = computed(() => {
    const b = this.board();
    if (!b) {
      return null;
    }
    if (b.month.status === 'live') {
      return 'شغال لحد دلوقتي';
    }
    if (b.month.status === 'closing') {
      const d = formatHijri(hijriOfKey(b.month.finalizesAt.slice(0, 10), this.hijri.offset()));
      return `بيتقفل — النتيجة النهائية ${d}`;
    }
    const calcDate = b.month.finalizedAt
      ? formatHijri(hijriOfKey(b.month.finalizedAt.slice(0, 10), this.hijri.offset()))
      : '';
    return `نهائي · اتحسب ${calcDate}`;
  });

  constructor() {
    effect(() => {
      if (this.routeMonth() === 'prev') {
        this.monthChoice.set('previous');
      }
    });

    effect(() => {
      const scope = this.effectiveScope();
      const month = this.activeMonth();
      const me = this.store.me();
      if (!me) {
        return;
      }
      untracked(() => {
        if (scope === null) {
          this.board.set(null);
          this.error.set(null);
          return;
        }
        void this.load(month, scope);
      });
    });
  }

  protected monthLabel(which: 'current' | 'previous'): string {
    const ref = which === 'previous' ? this.months().previous : this.months().current;
    return `${HIJRI_MONTHS[ref.hm - 1] ?? ''} ${ref.hy}`;
  }

  protected selectMonth(which: 'current' | 'previous'): void {
    this.monthChoice.set(which);
    this.sendNotice.set(null);
  }

  protected onPickGroup(id: string): void {
    this.pickedGroupId.set(id);
    this.sendNotice.set(null);
  }

  protected reload(): void {
    const scope = this.effectiveScope();
    if (scope !== null) {
      void this.load(this.activeMonth(), scope);
    }
  }

  protected bgOf(key: string): string {
    return avatarBackground(key as AvatarKey);
  }

  protected daysText(days: number): string {
    return daysLabel(days);
  }

  protected openSendDialog(): void {
    this.sendError.set(null);
    this.dialogOpen.set(true);
  }

  protected async confirmSend(): Promise<void> {
    const b = this.board();
    if (!b || this.sendBusy()) {
      return;
    }
    this.sendBusy.set(true);
    this.sendError.set(null);
    const res = await this.api.sendCongrats(this.activeMonth(), b.group?.id ?? null);
    this.sendBusy.set(false);
    if (!res.ok) {
      this.sendError.set(authErrorText(res.error));
      return;
    }

    this.dialogOpen.set(false);
    const { sent, alreadySent } = res.value;
    if (sent > 0) {
      this.sendNotice.set(`اتبعتت ${sent} تهنئة.`);
    } else if (alreadySent > 0) {
      this.sendNotice.set('التهاني دي اتبعتت قبل كده.');
    } else {
      this.sendNotice.set(null);
    }
    this.reload();
  }

  protected digitsSetting(): 'ar' | 'latn' {
    return this.local.settings().digits;
  }

  private async load(month: MonthRef, scope: AdminScopeValue): Promise<void> {
    const seq = ++this.latestSeq;
    this.loading.set(true);
    this.error.set(null);
    this.sendNotice.set(null);
    const res = await this.api.rankings(month, scope);
    if (seq !== this.latestSeq) {
      return;
    }
    this.loading.set(false);
    if (!res.ok) {
      this.board.set(null);
      this.error.set(res.error);
      return;
    }
    this.board.set(res.value);
  }
}
