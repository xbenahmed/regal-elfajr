import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { authErrorText } from '../../../core/auth-errors';
import { AuthService } from '../../../core/auth.service';
import { validateRequiredPassword } from '../../../core/validators';
import { PasswordFieldComponent } from '../../../shared/password-field/password-field.component';
import { RosetteComponent } from '../../../shared/rosette/rosette.component';

/** «حذف الحساب»: needs the password. Refused for the super admin (the server says so). */
@Component({
  imports: [PasswordFieldComponent, RosetteComponent, RouterLink],
  selector: 'app-delete-account',
  styleUrl: './delete-account.component.scss',
  templateUrl: './delete-account.component.html',
})
export class DeleteAccountComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly password = signal('');
  protected readonly passwordTouched = signal(false);
  protected readonly submitted = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly passwordError = computed(() =>
    this.passwordTouched() || this.submitted() ? validateRequiredPassword(this.password()) : null,
  );

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    this.submitted.set(true);
    if (this.busy() || validateRequiredPassword(this.password()) !== null) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      const result = await this.auth.deleteAccount(this.password());
      if (result.ok) {
        await this.router.navigateByUrl('/');
        return;
      }
      this.error.set(authErrorText(result.error));
    } finally {
      this.busy.set(false);
    }
  }
}
