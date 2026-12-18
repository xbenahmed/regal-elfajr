import { Component, computed, inject, signal } from '@angular/core';
import { AVATAR_KEYS, AvatarKey, avatarBackground } from '../../../core/avatars';
import { AuthService } from '../../../core/auth.service';
import { LocalStore } from '../../../core/local-store.service';
import { SyncService } from '../../../core/sync.service';
import { validateDisplayName } from '../../../core/validators';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { AvatarPickerComponent } from '../../../shared/avatar-picker/avatar-picker.component';

function toAvatarKey(value: string | null): AvatarKey {
  return (AVATAR_KEYS as readonly string[]).includes(value ?? '') ? (value as AvatarKey) : 'av1';
}

/** «حسابي» for a signed-in user: avatar, name, email, the leaderboard switch and the sync line. */
@Component({
  imports: [ArDigitsPipe, AvatarPickerComponent],
  selector: 'app-profile-card',
  styleUrl: './profile-card.component.scss',
  templateUrl: './profile-card.component.html',
})
export class ProfileCardComponent {
  protected readonly auth = inject(AuthService);
  protected readonly store = inject(LocalStore);
  protected readonly sync = inject(SyncService);
  protected readonly avatarBackground = avatarBackground;

  protected readonly avatarKey = computed<AvatarKey>(() => toAvatarKey(this.store.settings().avatarKey));
  protected readonly email = computed(() => this.auth.account()?.email ?? '');

  protected readonly editing = signal(false);
  protected readonly draftName = signal('');
  protected readonly draftAvatar = signal<AvatarKey>('av1');
  protected readonly nameTouched = signal(false);
  protected readonly submitted = signal(false);
  protected readonly nameError = computed(() =>
    this.nameTouched() || this.submitted() ? validateDisplayName(this.draftName()) : null,
  );

  protected toggleEdit(): void {
    if (this.editing()) {
      this.editing.set(false);
      return;
    }
    this.draftName.set(this.store.settings().name);
    this.draftAvatar.set(this.avatarKey());
    this.nameTouched.set(false);
    this.submitted.set(false);
    this.editing.set(true);
  }

  protected onNameInput(event: Event): void {
    this.draftName.set((event.target as HTMLInputElement).value);
  }

  /** Saves locally only; the sync service pushes the profile in the background. */
  protected async save(event?: Event): Promise<void> {
    event?.preventDefault();
    this.submitted.set(true);
    if (validateDisplayName(this.draftName()) !== null) {
      return;
    }
    await this.store.setSettings({ name: this.draftName().trim(), avatarKey: this.draftAvatar() });
    this.editing.set(false);
  }

  protected toggleLeaderboard(): void {
    void this.store.setSetting('showOnLeaderboard', !this.store.settings().showOnLeaderboard);
  }
}
