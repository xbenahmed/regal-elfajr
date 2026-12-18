import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { authErrorText } from '../../../core/auth-errors';
import { AuthService } from '../../../core/auth.service';
import { SyncService } from '../../../core/sync.service';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { PasswordFieldComponent } from '../../../shared/password-field/password-field.component';
import { RecoveryCodeComponent } from '../../../shared/recovery-code/recovery-code.component';

/** «حسابي» for a signed-in user: password, recovery code, sign-out and account deletion. */
@Component({
  imports: [ArDigitsPipe, PasswordFieldComponent, RecoveryCodeComponent, RouterLink],
  selector: 'app-security-section',
  styleUrl: './security-section.component.scss',
  templateUrl: './security-section.component.html',
})
export class SecuritySectionComponent {
  protected readonly auth = inject(AuthService);
  protected readonly sync = inject(SyncService);
  private readonly router = inject(Router);

  protected readonly codeOpen = signal(false);
  protected readonly password = signal('');
  protected readonly codeBusy = signal(false);
  protected readonly codeError = signal<string | null>(null);
  protected readonly newCode = signal<string | null>(null);

  protected readonly confirmOpen = signal(false);

  protected toggleCode(): void {
    this.codeOpen.update(open => !open);
    this.password.set('');
    this.codeError.set(null);
  }

  /** Asks for the password, then shows the new recovery code once. */
  protected async createCode(): Promise<void> {
    if (this.codeBusy()) return;
    this.codeBusy.set(true);
    this.codeError.set(null);
    const result = await this.auth.newRecoveryCode(this.password());
    this.codeBusy.set(false);
    if (result.ok) {
      this.password.set('');
      this.codeOpen.set(false);
      this.newCode.set(result.value.recoveryCode);
      return;
    }
    this.codeError.set(authErrorText(result.error));
  }

  protected async logout(): Promise<void> {
    const result = await this.auth.logout();
    if (result === 'unsynced') {
      this.confirmOpen.set(true);
      return;
    }
    await this.router.navigateByUrl('/');
  }

  /** The user chose to sign out although rows are still unsynced. */
  protected async forceLogout(): Promise<void> {
    this.confirmOpen.set(false);
    await this.auth.logout(true);
    await this.router.navigateByUrl('/');
  }
}
