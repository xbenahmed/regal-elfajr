import { Component, model } from '@angular/core';

// TODO: replace with the AVATAR_KEYS export from core/avatars.ts once it exists.
const AVATAR_KEYS = ['av1', 'av2', 'av3', 'av4', 'av5'] as const;
export type AvatarKey = (typeof AVATAR_KEYS)[number];

@Component({
  selector: 'app-avatar-picker',
  styleUrl: './avatar-picker.component.scss',
  templateUrl: './avatar-picker.component.html',
})
export class AvatarPickerComponent {
  readonly keys = AVATAR_KEYS;
  readonly selected = model<AvatarKey>('av1');

  select(key: AvatarKey): void {
    this.selected.set(key);
  }
}
