import { Component, ElementRef, OnInit, computed, inject, input, output, signal, viewChild } from '@angular/core';
import { AuthService } from '../../../../core/auth.service';
import { authErrorText } from '../../../../core/auth-errors';
import { ClockService } from '../../../../core/clock.service';
import { relativeDay } from '../../../../core/relative-day';
import { validateDisplayName, validateEmail } from '../../../../core/validators';
import { ArDigitsPipe } from '../../../../shared/ar-digits.pipe';
import { AdminApiService } from '../../admin-api.service';
import type { AdminAccountRow, AdminGroupRef } from '../../admin.models';
import { TempPasswordComponent } from '../../temp-password/temp-password.component';

/** Adds the id when it is missing, removes it when it is there. */
function toggleId(ids: string[], id: string): string[] {
  return ids.includes(id) ? ids.filter(x => x !== id) : [...ids, id];
}

/** The text of an input event's target. */
function inputValue(event: Event): string {
  return (event.target as HTMLInputElement).value;
}

/**
 * M3 Task 21b: super-admin only. The «الأدمنز» table, the edit-groups dialog with demote, and the add-admin
 * dialog. The groups page calls `openAdd()` from its «+ أدمن جديد» button (viewChild).
 */
@Component({
  imports: [ArDigitsPipe, TempPasswordComponent],
  selector: 'app-admins-section',
  styleUrl: './admins-section.component.scss',
  templateUrl: './admins-section.component.html',
})
export class AdminsSectionComponent implements OnInit {
  private readonly api = inject(AdminApiService);
  private readonly auth = inject(AuthService);
  private readonly clock = inject(ClockService);

  /** Every group (active or not), for the «مسؤول عن» checkboxes. */
  readonly groups = input<AdminGroupRef[]>([]);
  /** An admin was added, re-assigned or demoted: the parent reloads the group cards («الأدمن: …»). */
  readonly changed = output<void>();

  private readonly editDialog = viewChild.required<ElementRef<HTMLDialogElement>>('editDialog');
  private readonly addDialog = viewChild.required<ElementRef<HTMLDialogElement>>('addDialog');

  protected readonly admins = signal<AdminAccountRow[]>([]);
  protected readonly loadError = signal<string | null>(null);
  protected readonly currentUserId = computed(() => this.auth.account()?.userId ?? null);
  protected readonly today = this.clock.today;
  protected readonly busy = signal(false);

  // Edit / demote dialog.
  protected readonly editTarget = signal<AdminAccountRow | null>(null);
  protected readonly editGroupIds = signal<string[]>([]);
  protected readonly editError = signal<string | null>(null);
  protected readonly confirmDemote = signal(false);

  // Add dialog.
  protected readonly addEmail = signal('');
  protected readonly addName = signal('');
  protected readonly addGroupIds = signal<string[]>([]);
  protected readonly needsName = signal(false);
  protected readonly addEmailTouched = signal(false);
  protected readonly addNameTouched = signal(false);
  protected readonly addSubmitted = signal(false);
  protected readonly addError = signal<string | null>(null);
  protected readonly tempPassword = signal<string | null>(null);

  protected readonly addEmailError = computed(() =>
    this.addEmailTouched() || this.addSubmitted() ? validateEmail(this.addEmail()) : null,
  );
  protected readonly addNameError = computed(() =>
    this.needsName() && (this.addNameTouched() || this.addSubmitted()) ? validateDisplayName(this.addName()) : null,
  );

  ngOnInit(): void {
    void this.load();
  }

  /** Opens the add-admin dialog, with an empty form. */
  openAdd(): void {
    this.addEmail.set('');
    this.addName.set('');
    this.addGroupIds.set([]);
    this.needsName.set(false);
    this.addEmailTouched.set(false);
    this.addNameTouched.set(false);
    this.addSubmitted.set(false);
    this.addError.set(null);
    this.tempPassword.set(null);
    const dialog = this.addDialog().nativeElement;
    if (!dialog.open) {
      dialog.showModal();
    }
  }

  protected openEdit(row: AdminAccountRow): void {
    this.editTarget.set(row);
    this.editGroupIds.set(row.groups.map(g => g.id));
    this.editError.set(null);
    this.confirmDemote.set(false);
    const dialog = this.editDialog().nativeElement;
    if (!dialog.open) {
      dialog.showModal();
    }
  }

  protected toggleEditGroup(id: string): void {
    this.editGroupIds.update(ids => toggleId(ids, id));
  }

  protected toggleAddGroup(id: string): void {
    this.addGroupIds.update(ids => toggleId(ids, id));
  }

  protected emailInput(event: Event): void {
    this.addEmail.set(inputValue(event));
  }

  protected nameInput(event: Event): void {
    this.addName.set(inputValue(event));
  }

  /** Esc is ignored while a request is running, so the dialog cannot close before the answer comes back. */
  protected onCancel(event: Event): void {
    if (this.busy()) {
      event.preventDefault();
    }
  }

  protected onEditClosed(): void {
    this.editTarget.set(null);
    this.editError.set(null);
    this.confirmDemote.set(false);
  }

  /** The temporary password is only kept while the dialog is open. */
  protected onAddClosed(): void {
    this.tempPassword.set(null);
    this.addError.set(null);
  }

  protected closeAdd(): void {
    this.addDialog().nativeElement.close();
  }

  protected groupsText(row: AdminAccountRow): string {
    if (row.role === 'SuperAdmin') {
      return 'الكل';
    }
    return row.groups.length > 0 ? row.groups.map(g => g.name).join('، ') : '—';
  }

  protected lastSeen(row: AdminAccountRow): string {
    return row.lastSeenAt ? relativeDay(row.lastSeenAt, this.today()) : '—';
  }

  protected async saveGroups(): Promise<void> {
    const row = this.editTarget();
    if (!row || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.editError.set(null);
    const result = await this.api.setAdminGroups(row.id, this.editGroupIds());
    this.busy.set(false);
    if (!result.ok) {
      this.editError.set(authErrorText(result.error));
      return;
    }
    await this.load();
    this.changed.emit();
    this.editDialog().nativeElement.close();
  }

  protected async demote(): Promise<void> {
    const row = this.editTarget();
    if (!row || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.editError.set(null);
    const result = await this.api.demoteAdmin(row.id);
    this.busy.set(false);
    if (!result.ok) {
      this.editError.set(authErrorText(result.error));
      return;
    }
    await this.load();
    this.changed.emit();
    this.editDialog().nativeElement.close();
  }

  /**
   * «حفظ». On `user_not_found` the name field appears and the next submit sends the name,
   * which creates the account with a temporary password.
   */
  protected async saveAdd(event: Event): Promise<void> {
    event.preventDefault();
    this.addSubmitted.set(true);
    if (
      this.busy() ||
      validateEmail(this.addEmail()) !== null ||
      (this.needsName() && validateDisplayName(this.addName()) !== null)
    ) {
      return;
    }
    this.busy.set(true);
    this.addError.set(null);
    const result = await this.api.addAdmin({
      email: this.addEmail().trim(),
      displayName: this.needsName() ? this.addName().trim() : null,
      groupIds: this.addGroupIds(),
    });
    this.busy.set(false);
    if (!result.ok) {
      if (result.error === 'user_not_found') {
        this.needsName.set(true);
        this.addNameTouched.set(false);
        this.addSubmitted.set(false);
      }
      this.addError.set(authErrorText(result.error));
      return;
    }
    await this.load();
    this.changed.emit();
    const password = result.value.temporaryPassword;
    if (password) {
      this.tempPassword.set(password);
    } else {
      this.closeAdd();
    }
  }

  private async load(): Promise<void> {
    const result = await this.api.admins();
    if (result.ok) {
      this.admins.set(result.value.items);
      this.loadError.set(null);
    } else {
      this.loadError.set(authErrorText(result.error));
    }
  }
}
