import { Component, DestroyRef, ElementRef, computed, inject, output, signal, viewChild } from '@angular/core';
import { authErrorText } from '../../../core/auth-errors';
import { GROUP_KIND_LABELS, SELF_GROUP_KINDS } from '../../../core/group-kinds';
import { GroupsService } from '../../../core/groups.service';
import { inviteLink, inviteMessage, whatsAppInviteUrl } from '../../../core/invite-code';
import type { MyGroup, SelfGroupKind } from '../../../core/models';
import { validateDisplayName, validateMaxLength } from '../../../core/validators';

const NAME_MIN = 2;
const NAME_MAX = 60;
const PLACE_MAX = 80;
const COPIED_MS = 2000;

function fieldValue(event: Event): string {
  return (event.target as HTMLInputElement | HTMLSelectElement).value;
}

/**
 * Self-serve «أنشئ مجموعة» dialog: validated form -> server creation -> success screen with invite link,
 * Copy, Web Share (clipboard fallback), and WhatsApp link.
 */
@Component({
  selector: 'app-create-group-dialog',
  styleUrl: './create-group-dialog.component.scss',
  templateUrl: './create-group-dialog.component.html',
})
export class CreateGroupDialogComponent {
  private readonly groups = inject(GroupsService);

  /** Emitted immediately upon creation so parent selects the newly created group. */
  readonly createdGroup = output<MyGroup>();

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly kinds = SELF_GROUP_KINDS;
  protected readonly kindLabels = GROUP_KIND_LABELS;

  protected readonly name = signal('');
  protected readonly kind = signal<SelfGroupKind>('friends');
  protected readonly place = signal('');
  protected readonly nameTouched = signal(false);
  protected readonly placeTouched = signal(false);
  protected readonly submitted = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly created = signal<MyGroup | null>(null);
  protected readonly copied = signal(false);

  private copyTimer: ReturnType<typeof setTimeout> | undefined;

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

  protected readonly shareLink = computed(() => {
    const group = this.created();
    return group ? inviteLink(group.inviteCode, window.location.origin) : '';
  });

  protected readonly whatsAppUrl = computed(() => {
    const group = this.created();
    return group ? whatsAppInviteUrl(group.name, this.shareLink()) : '#';
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.copyTimer));
  }

  open(): void {
    this.reset();
    const el = this.dialog().nativeElement;
    if (!el.open) {
      el.showModal();
    }
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected onClosed(): void {
    this.reset();
  }

  protected setName(event: Event): void {
    this.name.set(fieldValue(event));
  }

  protected setKind(event: Event): void {
    const chosen = SELF_GROUP_KINDS.find(k => k === fieldValue(event));
    if (chosen) {
      this.kind.set(chosen);
    }
  }

  protected setPlace(event: Event): void {
    this.place.set(fieldValue(event));
  }

  protected submit(event: Event): void {
    event.preventDefault();
    void this.save();
  }

  protected async copyLink(): Promise<void> {
    const link = this.shareLink();
    if (!link) {
      return;
    }
    try {
      await navigator.clipboard.writeText(link);
    } catch {
      return;
    }
    this.copied.set(true);
    clearTimeout(this.copyTimer);
    this.copyTimer = setTimeout(() => this.copied.set(false), COPIED_MS);
  }

  protected async shareNative(): Promise<void> {
    const group = this.created();
    const link = this.shareLink();
    if (!group || !link) {
      return;
    }
    if (typeof navigator.share === 'function') {
      try {
        await navigator.share({ title: group.name, text: inviteMessage(group.name, link), url: link });
        return;
      } catch (err) {
        if (err instanceof DOMException && err.name === 'AbortError') {
          return;
        }
        // Web Share failed: fall back to clipboard copy.
      }
    }
    await this.copyLink();
  }

  private reset(): void {
    clearTimeout(this.copyTimer);
    this.name.set('');
    this.kind.set('friends');
    this.place.set('');
    this.nameTouched.set(false);
    this.placeTouched.set(false);
    this.submitted.set(false);
    this.busy.set(false);
    this.error.set(null);
    this.created.set(null);
    this.copied.set(false);
  }

  private async save(): Promise<void> {
    this.submitted.set(true);
    if (this.busy()) {
      return;
    }
    const name = this.name().trim();
    const place = this.place().trim();
    const invalid =
      validateDisplayName(name, { min: NAME_MIN, max: NAME_MAX, requiredMessage: 'اكتب اسم المجموعة.' }) !== null ||
      validateMaxLength(place, PLACE_MAX, 'المكان لازم يكون ٨٠ حرف بالكتير.') !== null;
    if (invalid) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    const res = await this.groups.create({ name, kind: this.kind(), place: place || null });
    this.busy.set(false);
    if (!res.ok) {
      this.error.set(authErrorText(res.error));
      return;
    }
    this.created.set(res.value);
    this.createdGroup.emit(res.value);
  }
}
