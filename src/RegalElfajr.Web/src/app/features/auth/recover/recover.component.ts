import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { authErrorText } from '../../../core/auth-errors';
import { AuthService } from '../../../core/auth.service';
import { formatRecoveryInput } from '../../../core/recovery-code';
import { validateEmail, validateNewPassword, validateRecoveryCode } from '../../../core/validators';
import { PasswordFieldComponent } from '../../../shared/password-field/password-field.component';
import { RecoveryCodeComponent } from '../../../shared/recovery-code/recovery-code.component';

@Component({
  selector: 'app-recover',
  imports: [RouterLink, PasswordFieldComponent, RecoveryCodeComponent],
  styleUrl: './recover.component.scss',
  templateUrl: './recover.component.html',
})
export class RecoverComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly email = signal('');
  readonly code = signal('');
  readonly newPassword = signal('');
  readonly emailTouched = signal(false);
  readonly codeTouched = signal(false);
  readonly passwordTouched = signal(false);
  readonly submitted = signal(false);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  /** Set after a successful recover: the NEW recovery code, shown once. */
  readonly newCode = signal<string | null>(null);

  readonly emailError = computed(() =>
    this.emailTouched() || this.submitted() ? validateEmail(this.email()) : null,
  );
  readonly codeError = computed(() =>
    this.codeTouched() || this.submitted() ? validateRecoveryCode(this.code()) : null,
  );
  readonly passwordError = computed(() =>
    this.passwordTouched() || this.submitted() ? validateNewPassword(this.newPassword()) : null,
  );

  valueOf(event: Event): string {
    return (event.target as HTMLInputElement).value;
  }

  onCodeInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const formatted = formatRecoveryInput(input.value);
    input.value = formatted;
    this.code.set(formatted);
  }

  async submit(event: Event): Promise<void> {
    event.preventDefault();
    this.submitted.set(true);
    if (
      this.busy() ||
      validateEmail(this.email()) !== null ||
      validateRecoveryCode(this.code()) !== null ||
      validateNewPassword(this.newPassword()) !== null
    ) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      const result = await this.auth.recover(this.email().trim(), this.code(), this.newPassword());
      if (result.ok) {
        this.newCode.set(result.value.recoveryCode);
      } else {
        this.error.set(authErrorText(result.error));
      }
    } finally {
      this.busy.set(false);
    }
  }

  async finish(): Promise<void> {
    await this.router.navigateByUrl('/today');
  }
}
