import { Component, model } from '@angular/core';
import { AVATAR_KEYS, type AvatarKey } from '../../core/avatars';

export type { AvatarKey };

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
