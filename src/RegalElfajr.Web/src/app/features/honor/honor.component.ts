import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import type { AuthError } from '../../core/auth-errors';
import { ClockService } from '../../core/clock.service';
import { GroupsService } from '../../core/groups.service';
import { HIJRI_MONTHS, HijriService, formatHijri, hijriOfKey } from '../../core/hijri.service';
import { LeaderboardService } from '../../core/leaderboard.service';
import { LocalStore } from '../../core/local-store.service';
import type { BoardRef, MonthRef } from '../../core/models';
import { currentAndPrevious, defaultMonth } from '../../core/ranking-months';
import { relativeDay } from '../../core/relative-day';
import { ArDigitsPipe } from '../../shared/ar-digits.pipe';
import { RosetteComponent } from '../../shared/rosette/rosette.component';
import { ThemeToggleComponent } from '../../shared/theme-toggle/theme-toggle.component';
import { GroupTabsComponent } from '../groups/group-tabs/group-tabs.component';
import { CongratsCardComponent } from './congrats-card/congrats-card.component';
import { PodiumComponent } from './podium/podium.component';
import { RankListComponent } from './rank-list/rank-list.component';

/** «لوحة الشرف». Guests get zero network calls; signed-in members get boards, podium, and certificates. */
@Component({
  imports: [
    ArDigitsPipe,
    CongratsCardComponent,
    GroupTabsComponent,
    PodiumComponent,
    RankListComponent,
    RosetteComponent,
    RouterLink,
    ThemeToggleComponent,
  ],
  selector: 'app-honor',
  styleUrl: './honor.component.scss',
  templateUrl: './honor.component.html',
})
export class HonorComponent {
  protected readonly auth = inject(AuthService);
  private readonly store = inject(LocalStore);
  private readonly hijri = inject(HijriService);
  private readonly clock = inject(ClockService);
  protected readonly groups = inject(GroupsService);
  protected readonly leaderboard = inject(LeaderboardService);
  private readonly route = inject(ActivatedRoute);

  private readonly routeTab = toSignal(
    this.route.queryParamMap.pipe(map(p => p.get('tab'))),
    { initialValue: this.route.snapshot.queryParamMap.get('tab') },
  );

  protected readonly selectedTab = signal<'global' | string>('global');
  protected readonly monthChoice = signal<'current' | 'previous'>(defaultMonth(this.hijri.today()));
  protected readonly loadError = signal<AuthError | null>(null);
  protected readonly loadingBoard = signal(false);
  protected readonly certBusy = signal(false);
  protected readonly certSaved = signal(false);

  private loadSeq = 0;

  protected readonly months = computed(() => currentAndPrevious(this.hijri.today()));
  protected readonly activeMonth = computed<MonthRef>(() =>
    this.monthChoice() === 'previous' ? this.months().previous : this.months().current,
  );
  protected readonly boardRef = computed<BoardRef>(() => {
    const tab = this.selectedTab();
    return tab === 'global' ? { kind: 'global' } : { kind: 'group', id: tab };
  });

  protected readonly cachedBoard = computed(() =>
    this.leaderboard.board(this.boardRef(), this.activeMonth())(),
  );
  protected readonly board = computed(() => this.cachedBoard()?.data ?? null);
  protected readonly myName = computed(() => this.store.settings().name || 'صديق من رجال الفجر');

  protected readonly subtitle = computed(() => {
    const b = this.board();
    const m = b?.month ?? this.activeMonth();
    const mName = HIJRI_MONTHS[m.hm - 1] ?? '';
    if (this.selectedTab() === 'global') {
      const topN = b?.topN ?? 100;
      return `شهر ${mName} ${m.hy} · أفضل ${topN} من رجال الفجر`;
    }
    const grp = b?.group?.name ?? this.groups.groups().find(g => g.id === this.selectedTab())?.name ?? '';
    return grp ? `شهر ${mName} ${m.hy} · أوائل «${grp}»` : `شهر ${mName} ${m.hy}`;
  });

  protected readonly statusLine = computed(() => {
    const b = this.board();
    if (!b) {
      return null;
    }
    if (b.month.status === 'live') {
      return 'الترتيب لسه شغال وبيتحدّث كل شوية.';
    }
    if (b.month.status === 'closing') {
      const dateStr = formatHijri(hijriOfKey(b.month.finalizesAt.slice(0, 10), this.hijri.offset()));
      return `الشهر خلص — النتيجة النهائية بتطلع ${dateStr}.`;
    }
    return 'النتيجة النهائية';
  });

  protected readonly cacheStamp = computed(() => {
    const cached = this.cachedBoard();
    if (!cached || this.loadError() !== 'offline') {
      return null;
    }
    return `آخر تحديث ${relativeDay(cached.fetchedAt, this.clock.today())}`;
  });

  protected readonly topThree = computed(() => (this.board()?.items ?? []).slice(0, 3));
  protected readonly restItems = computed(() => (this.board()?.items ?? []).slice(3));
  protected readonly pinnedMe = computed(() => {
    const b = this.board();
    return Boolean(b && b.me !== null && !b.items.some(i => i.isMe));
  });

  constructor() {
    effect(() => {
      const tab = this.routeTab();
      this.selectedTab.set(tab && tab !== 'global' ? tab : 'global');
    });

    effect(() => {
      const signed = this.auth.signedIn();
      const expired = this.auth.sessionExpired();
      const ref = this.boardRef();
      const month = this.activeMonth();
      if (!signed || expired) {
        return;
      }
      untracked(() => {
        void this.groups.refresh();
        void this.leaderboard.refreshMine();
        void this.fetchBoard(ref, month);
      });
    });
  }

  protected monthLabel(which: 'current' | 'previous'): string {
    const ref = which === 'previous' ? this.months().previous : this.months().current;
    return `${HIJRI_MONTHS[ref.hm - 1] ?? ''} ${ref.hy}`;
  }

  protected selectTab(tab: 'global' | string): void {
    this.selectedTab.set(tab);
  }

  protected selectMonth(which: 'current' | 'previous'): void {
    this.monthChoice.set(which);
  }

  protected async downloadCertificate(): Promise<void> {
    const honor = this.leaderboard.myRanks()?.honor;
    if (!honor || this.certBusy()) {
      return;
    }
    this.certBusy.set(true);
    try {
      const { makeCertificate } = await import('./certificate/certificate');
      await makeCertificate({
        name: this.myName(),
        honor,
        digits: this.store.settings().digits,
      });
      this.certSaved.set(true);
    } finally {
      this.certBusy.set(false);
    }
  }

  private async fetchBoard(ref: BoardRef, month: MonthRef): Promise<void> {
    const seq = ++this.loadSeq;
    this.loadError.set(null);
    this.loadingBoard.set(true);
    const res = await this.leaderboard.refreshBoard(ref, month);
    if (seq !== this.loadSeq) {
      return;
    }
    this.loadingBoard.set(false);
    if (!res.ok) {
      this.loadError.set(res.error);
    }
  }
}
