import { Component, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { authErrorText } from '../../../core/auth-errors';
import type { AuthError } from '../../../core/auth-errors';
import { AdminApiService } from '../admin-api.service';
import { AdminScopeStore } from '../admin-scope.store';
import type { AdminGroup, AdminGroupRef, DateRange } from '../admin.models';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { AdminGroupCardComponent } from './admin-group-card/admin-group-card.component';
import { AdminsSectionComponent } from './admins-section/admins-section.component';
import { GroupDialogComponent } from './group-dialog/group-dialog.component';
import { InviteCodeDialogComponent } from './invite-code-dialog/invite-code-dialog.component';

interface RoleCard {
  title: string;
  items: readonly string[];
  highlighted: boolean;
}

/** The three role cards (design admin-groups.html lines 92–105). Copy is fixed. */
const ROLE_CARDS: readonly RoleCard[] = [
  {
    title: 'السوبر أدمن (إنت)',
    highlighted: true,
    items: [
      'يشوف كل المستخدمين وكل المجموعات',
      'يعمل مجموعات ويضيف أدمنز ويربطهم بيها',
      'يبعت للكل ويبعت تهاني الترتيب العام',
      'يضبط التاريخ الهجري والمواسم',
    ],
  },
  {
    title: 'أدمن المجموعة',
    highlighted: false,
    items: [
      'يشوف أعضاء مجموعاته بس وتقاريرهم',
      'يبعت لأعضاء مجموعاته',
      'يراجع ويبعت تهاني أوائل مجموعته',
      'يطلّع كود دعوة جديد لمجموعته',
    ],
  },
  {
    title: 'المستخدم',
    highlighted: false,
    items: [
      'ينضم لمجموعة أو أكتر بالكود',
      'يشوف ترتيبه العام وترتيبه في مجموعته',
      'يخرج من أي مجموعة في أي وقت',
      'يقرر يظهر اسمه في الترتيب ولا لأ',
    ],
  },
];

/**
 * «المجموعات والأدمنز» (super admin) and «مجموعاتي» (admin): the group cards, the group dialog,
 * the invite-code dialog and, for the super admin, the role cards and the admins section.
 * The API returns only the admin's own groups, so the page does not filter.
 */
@Component({
  imports: [
    AdminGroupCardComponent,
    AdminsSectionComponent,
    ArDigitsPipe,
    GroupDialogComponent,
    InviteCodeDialogComponent,
  ],
  selector: 'app-admin-groups',
  styleUrl: './groups.component.scss',
  templateUrl: './groups.component.html',
})
export class AdminGroupsComponent {
  protected readonly store = inject(AdminScopeStore);
  private readonly api = inject(AdminApiService);

  private readonly groupDialog = viewChild.required(GroupDialogComponent);
  private readonly inviteDialog = viewChild.required(InviteCodeDialogComponent);
  private readonly adminsSection = viewChild(AdminsSectionComponent);

  protected readonly roleCards = ROLE_CARDS;
  protected readonly errorText = authErrorText;

  protected readonly groups = signal<AdminGroup[]>([]);
  protected readonly ungroupedCount = signal<number | null>(null);
  protected readonly loaded = signal(false);
  protected readonly loading = signal(true);
  protected readonly error = signal<AuthError | null>(null);

  protected readonly groupRefs = computed<AdminGroupRef[]>(() =>
    this.groups().map(group => ({ id: group.id, name: group.name })),
  );
  protected readonly monthName = computed(() => this.store.month().name);

  protected createdDate(iso: string): string {
    const ms = Date.parse(iso);
    if (!Number.isFinite(ms)) {
      return '—';
    }
    return new Intl.DateTimeFormat('ar-EG', {
      timeZone: 'Africa/Cairo',
      year: 'numeric',
      month: 'short',
      day: 'numeric',
    }).format(ms);
  }

  /** Only the newest request may write the list (a month change can overtake a slow request). */
  private requestSeq = 0;

  constructor() {
    void this.store.load();
    effect(() => {
      const range = this.store.month().range;
      untracked(() => void this.load(range));
    });
  }

  protected retry(): void {
    void this.load(this.store.month().range);
  }

  /** After a save, a new code or an admin change: reloads the cards and the scope list. */
  protected reload(): void {
    void this.load(this.store.month().range);
    void this.store.reload();
  }

  protected openAddGroup(): void {
    this.groupDialog().openCreate();
  }

  protected openEditGroup(group: AdminGroup): void {
    this.groupDialog().openEdit(group);
  }

  protected openAddAdmin(): void {
    this.adminsSection()?.openAdd();
  }

  protected openRegenerate(group: AdminGroup): void {
    this.inviteDialog().open(group);
  }

  private async load(range: DateRange): Promise<void> {
    const seq = ++this.requestSeq;
    this.loading.set(true);
    this.error.set(null);
    const result = await this.api.groups(range);
    if (seq !== this.requestSeq) {
      return;
    }
    this.loading.set(false);
    if (result.ok) {
      this.groups.set(result.value.items);
      this.ungroupedCount.set(result.value.ungroupedCount);
      this.loaded.set(true);
    } else {
      this.error.set(result.error);
    }
  }
}
