import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth.service';
import { authErrorText } from '../../../core/auth-errors';
import { guestSummary, type GuestSummary } from '../../../core/guest-summary';
import { LocalStore } from '../../../core/local-store.service';
import { validateDisplayName, validateEmail, validateNewPassword } from '../../../core/validators';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { AvatarPickerComponent, type AvatarKey } from '../../../shared/avatar-picker/avatar-picker.component';
import { PasswordFieldComponent } from '../../../shared/password-field/password-field.component';
import { RecoveryCodeComponent } from '../../../shared/recovery-code/recovery-code.component';

const AVATAR_KEYS: readonly AvatarKey[] = ['av1', 'av2', 'av3', 'av4', 'av5'];

function toAvatarKey(value: string | null | undefined): AvatarKey {
  return AVATAR_KEYS.find((k) => k === value) ?? 'av1';
}

@Component({
  selector: 'app-register',
  imports: [RouterLink, ArDigitsPipe, AvatarPickerComponent, PasswordFieldComponent, RecoveryCodeComponent],
  styleUrl: './register.component.scss',
  templateUrl: './register.component.html',
})
export class RegisterComponent {
  private readonly store = inject(LocalStore);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  private readonly settings = this.store.settings();

  readonly summary = signal<GuestSummary | null>(null);
  readonly name = signal<string>(this.settings.name);
  readonly avatarKey = signal<AvatarKey>(toAvatarKey(this.settings.avatarKey));
  readonly email = signal('');
  readonly password = signal('');
  readonly showOnLeaderboard = signal(true);
  readonly nameTouched = signal(false);
  readonly emailTouched = signal(false);
  readonly passwordTouched = signal(false);
  readonly submitted = signal(false);

  readonly nameError = computed(() =>
    this.nameTouched() || this.submitted() ? validateDisplayName(this.name()) : null,
  );
  readonly emailError = computed(() =>
    this.emailTouched() || this.submitted() ? validateEmail(this.email()) : null,
  );
  readonly passwordError = computed(() =>
    this.passwordTouched() || this.submitted() ? validateNewPassword(this.password()) : null,
  );

  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly recoveryCode = signal<string | null>(null);
  /** Came from a /join link: the account is finished by joining the group. */
  readonly joinNote = computed(() => this.store.settings().pendingJoinCode !== null);

  constructor() {
    this.store
      .allLogs()
      .then((logs) => this.summary.set(guestSummary(logs)))
      .catch((err: unknown) => console.error('Could not read guest logs', err));
  }

  onNameInput(event: Event): void {
    this.name.set((event.target as HTMLInputElement).value);
  }

  onEmailInput(event: Event): void {
    this.email.set((event.target as HTMLInputElement).value);
  }

  onLeaderboardChange(event: Event): void {
    this.showOnLeaderboard.set((event.target as HTMLInputElement).checked);
  }

  async submit(event: Event): Promise<void> {
    event.preventDefault();
    this.submitted.set(true);
    if (
      this.busy() ||
      validateDisplayName(this.name()) !== null ||
      validateEmail(this.email()) !== null ||
      validateNewPassword(this.password()) !== null
    ) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      const result = await this.auth.register({
        name: this.name().trim(),
        avatarKey: this.avatarKey(),
        email: this.email().trim(),
        password: this.password(),
        showOnLeaderboard: this.showOnLeaderboard(),
      });
      if (result.ok) {
        this.recoveryCode.set(result.value.recoveryCode);
      } else {
        this.error.set(authErrorText(result.error));
      }
    } finally {
      this.busy.set(false);
    }
  }

  done(): void {
    void this.router.navigateByUrl(this.store.settings().pendingJoinCode ? '/groups' : '/today');
  }
}
