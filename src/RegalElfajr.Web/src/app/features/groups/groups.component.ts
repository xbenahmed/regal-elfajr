import {
  Component,
  ElementRef,
  Injector,
  OnInit,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { authErrorText, httpErrorToAuthError } from '../../core/auth-errors';
import { ClockService } from '../../core/clock.service';
import { EncouragementService, GroupReportReason } from '../../core/encouragement.service';
import { GroupsService } from '../../core/groups.service';
import { HIJRI_MONTHS, HijriService } from '../../core/hijri.service';
import { InboxService } from '../../core/inbox.service';
import { normalizeInviteCode } from '../../core/invite-code';
import { LeaderboardService } from '../../core/leaderboard.service';
import { LocalStore } from '../../core/local-store.service';
import type { GroupPreview, InboxMessage, MyGroup } from '../../core/models';
import { currentAndPrevious } from '../../core/ranking-months';
import { relativeDay } from '../../core/relative-day';
import { ToastService } from '../../core/toast.service';
import { ArDigitsPipe } from '../../shared/ar-digits.pipe';
import { RosetteComponent } from '../../shared/rosette/rosette.component';
import { ThemeToggleComponent } from '../../shared/theme-toggle/theme-toggle.component';
import { GroupCardComponent } from './group-card/group-card.component';
import { GroupTabsComponent } from './group-tabs/group-tabs.component';
import { GroupTopComponent } from './group-top/group-top.component';
import { InviteCardComponent } from './invite-card/invite-card.component';
import { JoinCardComponent } from './join-card/join-card.component';
import { JoinConfirmComponent } from './join-confirm/join-confirm.component';
import { RankTilesComponent } from './rank-tiles/rank-tiles.component';
import { CreateGroupDialogComponent } from './create-group-dialog/create-group-dialog.component';

/** A code that passed the preview: the consent step is open for it. */
interface PendingJoin {
  code: string;
  preview: GroupPreview;
}

/**
 * «مجموعتي». A guest sees the save-progress card. Signed in: the header, the inbox row, one tab per group with its
 * card, the latest group message, the invite and leave, and the join flow (typed, from a link, or pending).
 */
@Component({
  imports: [
    ArDigitsPipe,
    CreateGroupDialogComponent,
    GroupCardComponent,
    GroupTabsComponent,
    GroupTopComponent,
    InviteCardComponent,
    JoinCardComponent,
    JoinConfirmComponent,
    RankTilesComponent,
    RosetteComponent,
    RouterLink,
    ThemeToggleComponent,
  ],
  selector: 'app-groups',
  styleUrl: './groups.component.scss',
  templateUrl: './groups.component.html',
})
export class GroupsComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly encouragement = inject(EncouragementService);
  private readonly toast = inject(ToastService);
  private readonly groupsService = inject(GroupsService);
  private readonly inbox = inject(InboxService);
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);
  private readonly hijri = inject(HijriService);
  protected readonly leaderboard = inject(LeaderboardService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);

  private readonly joinSlot = viewChild<ElementRef<HTMLElement>>('joinSlot');
  private readonly confirmSlot = viewChild<ElementRef<HTMLElement>>('confirmSlot');
  private readonly leaveDialog = viewChild<ElementRef<HTMLDialogElement>>('leaveDialog');
  private readonly createDialog = viewChild(CreateGroupDialogComponent);

  protected readonly ready = this.store.ready;
  protected readonly signedIn = this.auth.signedIn;
  protected readonly groups = this.groupsService.groups;
  protected readonly loaded = this.groupsService.loaded;
  protected readonly unread = this.inbox.unread;

  /** The tab the user picked; null or a left group falls back to the first group. */
  private readonly selectedId = signal<string | null>(null);
  protected readonly selected = computed<MyGroup | null>(() => {
    const list = this.groups();
    return list.find(g => g.id === this.selectedId()) ?? list.at(0) ?? null;
  });

  /** The newest message of the selected group (the inbox is newest first). */
  protected readonly latest = computed<InboxMessage | null>(() => {
    const group = this.selected();
    if (!group) {
      return null;
    }
    return this.inbox.messages().find(m => m.group?.id === group.id) ?? null;
  });

  protected readonly pending = signal<PendingJoin | null>(null);
  protected readonly joinBusy = signal(false);
  protected readonly joinError = signal<string | null>(null);
  protected readonly confirmBusy = signal(false);
  protected readonly confirmError = signal<string | null>(null);
  /** Name of the group the user just joined, shown until the next join action. */
  protected readonly joinedName = signal<string | null>(null);

  /** The group the leave dialog is about; set while the dialog is open. */
  protected readonly leaving = signal<MyGroup | null>(null);
  protected readonly leaveBusy = signal(false);
  protected readonly leaveError = signal<string | null>(null);

  protected readonly currentMonth = computed(() => currentAndPrevious(this.hijri.today()).current);
  protected readonly currentMonthName = computed(() => HIJRI_MONTHS[this.currentMonth().hm - 1] ?? '');
  protected readonly myName = computed(() => this.store.settings().name);
  protected readonly myGroupRank = computed(() => {
    const g = this.selected();
    if (!g) {
      return null;
    }
    return this.leaderboard.myRanks()?.groups.find(r => r.groupId === g.id) ?? null;
  });
  protected readonly globalRank = computed(() => this.leaderboard.myRanks()?.global?.rank ?? null);
  protected readonly selectedBoard = computed(() => {
    const g = this.selected();
    if (!g) {
      return null;
    }
    return this.leaderboard.board({ kind: 'group', id: g.id }, this.currentMonth())()?.data ?? null;
  });

  constructor() {
    effect(() => {
      const signed = this.auth.signedIn();
      const expired = this.auth.sessionExpired();
      const group = this.selected();
      const month = this.currentMonth();
      if (!signed || expired || !group) {
        return;
      }
      untracked(() => {
        void this.leaderboard.refreshBoard({ kind: 'group', id: group.id }, month);
      });
    });
  }

  ngOnInit(): void {
    void this.start();
  }

  protected dayOf(iso: string): string {
    return relativeDay(iso, this.clock.today());
  }

  protected select(id: string): void {
    this.selectedId.set(id);
  }

  protected readonly joinSheetOpen = signal(false);

  protected scrollToJoin(): void {
    this.joinError.set(null);
    this.joinSheetOpen.set(true);
  }

  protected closeJoinSheet(): void {
    this.joinSheetOpen.set(false);
  }

  protected openCreate(): void {
    this.createDialog()?.open();
  }

  protected onCreated(group: MyGroup): void {
    this.selectedId.set(group.id);
    this.joinedName.set(group.name);
  }

  /** From the join card: the raw typed code. Checks the format, then asks the server who the group is. */
  protected async onCode(raw: string): Promise<void> {
    this.joinedName.set(null);
    const code = normalizeInviteCode(raw);
    if (code === null) {
      this.joinError.set(authErrorText('invalid_code'));
      return;
    }

    this.joinError.set(null);
    this.joinBusy.set(true);
    const result = await this.groupsService.preview(code);
    this.joinBusy.set(false);
    if (!result.ok) {
      this.joinError.set(authErrorText(result.error));
      return;
    }

    this.confirmError.set(null);
    this.joinSheetOpen.set(false);
    this.pending.set({ code, preview: result.value });
    afterNextRender(() => this.confirmSlot()?.nativeElement.scrollIntoView({ block: 'start' }), {
      injector: this.injector,
    });
  }

  protected async confirmJoin(): Promise<void> {
    const join = this.pending();
    if (!join || this.confirmBusy()) {
      return;
    }

    this.confirmBusy.set(true);
    this.confirmError.set(null);
    const result = await this.groupsService.join(join.code);
    this.confirmBusy.set(false);
    if (!result.ok) {
      this.confirmError.set(authErrorText(result.error));
      return;
    }

    this.pending.set(null);
    this.selectedId.set(result.value.id);
    this.joinedName.set(result.value.name);
  }

  protected cancelJoin(): void {
    this.pending.set(null);
    this.confirmError.set(null);
  }

  protected openLeave(group: MyGroup): void {
    this.leaveError.set(null);
    this.leaving.set(group);
    const dialog = this.leaveDialog()?.nativeElement;
    if (dialog && !dialog.open) {
      dialog.showModal();
    }
  }

  protected closeLeave(): void {
    this.leaveDialog()?.nativeElement.close();
  }

  /** Runs on every close (buttons, Escape, or the browser), so the dialog never keeps a stale group. */
  protected onLeaveClosed(): void {
    this.leaving.set(null);
    this.leaveError.set(null);
  }

  protected async leaveGroup(): Promise<void> {
    const group = this.leaving();
    if (!group || this.leaveBusy()) {
      return;
    }

    this.leaveBusy.set(true);
    this.leaveError.set(null);
    const result = await this.groupsService.leave(group.id);
    this.leaveBusy.set(false);
    if (!result.ok) {
      this.leaveError.set(authErrorText(result.error));
      return;
    }

    if (this.selectedId() === group.id) {
      this.selectedId.set(null);
    }
    this.closeLeave();
  }

  protected readonly reportOpen = signal(false);
  protected readonly reportReason = signal<GroupReportReason>('inappropriate_name');
  protected readonly reportBusy = signal(false);

  protected async submitReport(groupId: string): Promise<void> {
    if (this.reportBusy()) return;
    this.reportBusy.set(true);
    try {
      await this.encouragement.reportGroup(groupId, this.reportReason());
      this.toast.show('تم استلام بلاغك للمراجعة.');
      this.reportOpen.set(false);
    } catch (err) {
      this.toast.show(authErrorText(httpErrorToAuthError(err)));
    } finally {
      this.reportBusy.set(false);
    }
  }

  protected async submitPreviewReport(code: string): Promise<void> {
    if (this.reportBusy()) return;
    this.reportBusy.set(true);
    try {
      await this.encouragement.reportByCode(code, 'inappropriate_name');
      this.toast.show('تم استلام بلاغك للمراجعة.');
    } catch (err) {
      this.toast.show(authErrorText(httpErrorToAuthError(err)));
    } finally {
      this.reportBusy.set(false);
    }
  }

  /**
   * On open, when signed in: refresh «مجموعتي» and the inbox, then open the join flow for `?code=` or, failing that,
   * for the code kept from a join link before sign-up. The code is taken out of the URL and the settings first.
   */
  private async start(): Promise<void> {
    await this.store.loaded;
    if (!this.auth.signedIn()) {
      return;
    }

    void this.groupsService.refresh();
    void this.inbox.refresh();
    void this.leaderboard.refreshMine();

    const fromQuery = this.route.snapshot.queryParamMap.get('code');
    const code = fromQuery || this.store.settings().pendingJoinCode;
    if (!code) {
      return;
    }

    await this.store.setSettings({ pendingJoinCode: null });
    if (fromQuery !== null) {
      await this.router.navigate([], { queryParams: { code: null }, queryParamsHandling: 'merge', replaceUrl: true });
    }
    await this.onCode(code);
  }
}
