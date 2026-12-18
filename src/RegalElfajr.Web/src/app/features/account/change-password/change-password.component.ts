import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { authErrorText } from '../../../core/auth-errors';
import { AuthService } from '../../../core/auth.service';
import { validateNewPassword, validateRequiredPassword } from '../../../core/validators';
import { PasswordFieldComponent } from '../../../shared/password-field/password-field.component';
import { RosetteComponent } from '../../../shared/rosette/rosette.component';

/** «غيّر كلمة السر». Normal variant from «حسابي»; the forced variant after an admin reset (MustChangePassword). */
@Component({
  imports: [PasswordFieldComponent, RosetteComponent, RouterLink],
  selector: 'app-change-password',
  styleUrl: './change-password.component.scss',
  templateUrl: './change-password.component.html',
})
export class ChangePasswordComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly forced = this.auth.mustChangePassword;
  protected readonly current = signal('');
  protected readonly next = signal('');
  protected readonly currentTouched = signal(false);
  protected readonly nextTouched = signal(false);
  protected readonly submitted = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly currentError = computed(() =>
    this.currentTouched() || this.submitted()
      ? validateRequiredPassword(this.current(), this.forced() ? 'اكتب كلمة السر المؤقتة.' : 'اكتب كلمة السر الحالية.')
      : null,
  );
  protected readonly nextError = computed(() =>
    this.nextTouched() || this.submitted() ? validateNewPassword(this.next()) : null,
  );

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    this.submitted.set(true);
    if (
      this.busy() ||
      validateRequiredPassword(this.current()) !== null ||
      validateNewPassword(this.next()) !== null
    ) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      const result = await this.auth.changePassword(this.current(), this.next());
      if (result.ok) {
        await this.router.navigateByUrl('/today');
        return;
      }
      this.error.set(authErrorText(result.error));
    } finally {
      this.busy.set(false);
    }
  }
}
