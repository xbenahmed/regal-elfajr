import { Component, ElementRef, computed, inject, output, signal, viewChild } from '@angular/core';
import { GROUP_KINDS, GROUP_KIND_LABELS } from '../../../../core/group-kinds';
import { authErrorText } from '../../../../core/auth-errors';
import type { GroupKind } from '../../../../core/models';
import { validateCodePrefix, validateDisplayName, validateMaxLength } from '../../../../core/validators';
import { AdminApiService } from '../../admin-api.service';
import type { AdminGroup } from '../../admin.models';
import { InviteCodeDialogComponent } from '../invite-code-dialog/invite-code-dialog.component';

const NAME_MIN = 2;
const NAME_MAX = 60;
const PLACE_MAX = 80;
const DEFAULT_CONGRATS_TOP_N = 10;

/** The value of an input or a select. */
function fieldValue(event: Event): string {
  return (event.target as HTMLInputElement | HTMLSelectElement).value;
}

/**
 * The group form: create («مجموعة جديدة») or edit («تعديل المجموعة»), in a native dialog.
 * Edit mode has the active switch and «كود جديد» (the invite-code dialog).
 */
@Component({
  imports: [InviteCodeDialogComponent],
  selector: 'app-group-dialog',
  styleUrl: './group-dialog.component.scss',
  templateUrl: './group-dialog.component.html',
})
export class GroupDialogComponent {
  private readonly api = inject(AdminApiService);

  /** Fired after a save or a new invite code, so the page reloads its cards. */
  readonly changed = output<void>();

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly invite = viewChild.required(InviteCodeDialogComponent);

  protected readonly kinds = GROUP_KINDS;
  protected readonly kindLabels = GROUP_KIND_LABELS;

  /** The group being edited, or null in create mode. */
  protected readonly editing = signal<AdminGroup | null>(null);
  protected readonly isEdit = computed(() => this.editing() !== null);
  protected readonly admins = computed(() => this.editing()?.admins ?? []);
  protected readonly confirmDelete = signal(false);
  protected readonly name = signal('');
  protected readonly kind = signal<GroupKind>('mosque');
  protected readonly place = signal('');
  protected readonly codePrefix = signal('');
  protected readonly isActive = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly nameTouched = signal(false);
  protected readonly placeTouched = signal(false);
  protected readonly codeTouched = signal(false);
  protected readonly submitted = signal(false);

  protected readonly nameError = computed(() =>
    this.nameTouched() || this.submitted()
      ? validateDisplayName(this.name(), { min: NAME_MIN, max: NAME_MAX, requiredMessage: 'اكتب اسم المجموعة.' })
      : null,
  );
  protected readonly placeError = computed(() =>
    this.placeTouched() || this.submitted()
      ? validateMaxLength(this.place(), PLACE_MAX, 'المكان لازم يكون ٨٠ حرف بالكتير.')
      : null,
  );
  protected readonly codeError = computed(() =>
    !this.isEdit() && (this.codeTouched() || this.submitted()) ? validateCodePrefix(this.codePrefix()) : null,
  );

  openCreate(): void {
    this.fill(null);
    this.dialog().nativeElement.showModal();
  }

  openEdit(group: AdminGroup): void {
    this.fill(group);
    this.dialog().nativeElement.showModal();
  }

  protected setName(event: Event): void {
    this.name.set(fieldValue(event));
  }

  protected setPlace(event: Event): void {
    this.place.set(fieldValue(event));
  }

  protected setCodePrefix(event: Event): void {
    this.codePrefix.set(fieldValue(event));
  }

  protected setKind(event: Event): void {
    const value = fieldValue(event);
    const kind = GROUP_KINDS.find(k => k === value);
    if (kind) {
      this.kind.set(kind);
    }
  }

  protected toggleActive(): void {
    this.isActive.update(active => !active);
  }

  protected submit(event: Event): void {
    event.preventDefault();
    void this.save();
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected regenerate(): void {
    const group = this.editing();
    if (group) {
      this.invite().open(group);
    }
  }

  protected async removeAdmin(userId: string): Promise<void> {
    const group = this.editing();
    if (!group || this.busy()) {
      return;
    }
    this.error.set(null);
    this.busy.set(true);
    const res = await this.api.removeGroupAdmin(group.id, userId);
    this.busy.set(false);
    if (!res.ok) {
      this.error.set(authErrorText(res.error));
      return;
    }
    this.editing.set({ ...group, admins: group.admins.filter(a => a.id !== userId) });
    this.changed.emit();
  }

  protected async deleteGroup(): Promise<void> {
    const group = this.editing();
    if (!group || this.busy()) {
      return;
    }
    this.error.set(null);
    this.busy.set(true);
    const res = await this.api.deleteGroup(group.id);
    this.busy.set(false);
    if (!res.ok) {
      this.error.set(authErrorText(res.error));
      return;
    }
    this.dialog().nativeElement.close();
    this.changed.emit();
  }

  private fill(group: AdminGroup | null): void {
    this.editing.set(group);
    this.confirmDelete.set(false);
    this.name.set(group?.name ?? '');
    this.kind.set(group?.kind ?? 'mosque');
    this.place.set(group?.place ?? '');
    this.codePrefix.set('');
    this.isActive.set(group?.isActive ?? true);
    this.busy.set(false);
    this.error.set(null);
    this.nameTouched.set(false);
    this.placeTouched.set(false);
    this.codeTouched.set(false);
    this.submitted.set(false);
  }

  private async save(): Promise<void> {
    this.submitted.set(true);
    if (this.busy()) {
      return;
    }
    const name = this.name().trim();
    const place = this.place().trim();
    const codePrefix = this.codePrefix().trim();
    const invalid =
      validateDisplayName(name, { min: NAME_MIN, max: NAME_MAX, requiredMessage: 'اكتب اسم المجموعة.' }) !== null ||
      validateMaxLength(place, PLACE_MAX, 'المكان لازم يكون ٨٠ حرف بالكتير.') !== null ||
      (!this.isEdit() && validateCodePrefix(codePrefix) !== null);
    if (invalid) {
      return;
    }

    this.error.set(null);
    this.busy.set(true);
    const group = this.editing();
    const result = group
      ? await this.api.updateGroup(group.id, {
          name,
          kind: this.kind(),
          place: place || null,
          isActive: this.isActive(),
          congratsTopN: group.congratsTopN,
        })
      : await this.api.createGroup({
          name,
          kind: this.kind(),
          place: place || null,
          codePrefix: codePrefix || null,
          congratsTopN: DEFAULT_CONGRATS_TOP_N,
        });
    this.busy.set(false);
    if (!result.ok) {
      this.error.set(authErrorText(result.error));
      return;
    }
    this.dialog().nativeElement.close();
    this.changed.emit();
  }
}
