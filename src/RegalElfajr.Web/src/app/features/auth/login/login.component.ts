import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { authErrorText } from '../../../core/auth-errors';
import { AuthService } from '../../../core/auth.service';
import { LocalStore } from '../../../core/local-store.service';
import { validateEmail, validateRequiredPassword } from '../../../core/validators';
import { PasswordFieldComponent } from '../../../shared/password-field/password-field.component';

@Component({
  selector: 'app-login',
  imports: [RouterLink, PasswordFieldComponent],
  styleUrl: './login.component.scss',
  templateUrl: './login.component.html',
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly store = inject(LocalStore);
  private readonly router = inject(Router);

  readonly sessionExpired = this.auth.sessionExpired;
  readonly email = signal(this.auth.sessionExpired() ? (this.auth.account()?.email ?? '') : '');
  readonly password = signal('');
  readonly emailTouched = signal(false);
  readonly passwordTouched = signal(false);
  readonly submitted = signal(false);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly hasGuestLogs = signal(false);

  readonly emailError = computed(() =>
    this.emailTouched() || this.submitted() ? validateEmail(this.email()) : null,
  );
  readonly passwordError = computed(() =>
    this.passwordTouched() || this.submitted() ? validateRequiredPassword(this.password()) : null,
  );

  constructor() {
    void this.checkGuestLogs();
  }

  valueOf(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  async submit(event: Event): Promise<void> {
    event.preventDefault();
    this.submitted.set(true);
    if (this.busy() || validateEmail(this.email()) !== null || validateRequiredPassword(this.password()) !== null) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      const result = await this.auth.login(this.email().trim(), this.password());
      if (result.ok) {
        await this.router.navigateByUrl(this.store.settings().pendingJoinCode ? '/groups' : '/today');
      } else {
        this.error.set(authErrorText(result.error));
      }
    } finally {
      this.busy.set(false);
    }
  }

  /** Guest logs on this device and no account: the login will merge them into the account. */
  private async checkGuestLogs(): Promise<void> {
    await this.store.loaded;
    if (this.auth.signedIn()) return;
    const logs = await this.store.allLogs();
    this.hasGuestLogs.set(logs.length > 0);
  }
}
