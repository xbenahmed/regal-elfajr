import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DigitsSetting, FontScaleSetting, ZikrSizeSetting } from '../../core/models';
import { AuthService } from '../../core/auth.service';
import { HapticsService } from '../../core/haptics.service';
import { InstallPromptService } from '../../core/install-prompt.service';
import { LocalStore } from '../../core/local-store.service';
import { ThemeService, ThemeSetting } from '../../core/theme.service';
import { CreditComponent } from '../../shared/credit/credit.component';
import { InstallSheetComponent } from '../../shared/install-sheet/install-sheet.component';
import { RosetteComponent } from '../../shared/rosette/rosette.component';
import { ThemeToggleComponent } from '../../shared/theme-toggle/theme-toggle.component';
import { GuestCardComponent } from './guest-card/guest-card.component';
import { NotificationSettingsComponent } from './notification-settings/notification-settings.component';
import { ProfileCardComponent } from './profile-card/profile-card.component';
import { SecuritySectionComponent } from './security-section/security-section.component';

interface Choice<T extends string | number> {
  value: T;
  label: string;
  /** Latin labels keep their own direction inside the RTL screen. */
  dir: 'rtl' | 'ltr';
}

/** «حسابي»: guest notice, the theme, digits, and zikr size settings, and links to change challenges and the about screen. */
@Component({
  imports: [
    CreditComponent,
    GuestCardComponent,
    InstallSheetComponent,
    NotificationSettingsComponent,
    ProfileCardComponent,
    RosetteComponent,
    RouterLink,
    SecuritySectionComponent,
    ThemeToggleComponent,
  ],
  selector: 'app-account',
  styleUrl: './account.component.scss',
  templateUrl: './account.component.html',
})
export class AccountComponent {
  protected readonly auth = inject(AuthService);
  protected readonly haptics = inject(HapticsService);
  protected readonly installer = inject(InstallPromptService);
  protected readonly theme = inject(ThemeService);
  protected readonly store = inject(LocalStore);

  /** Shows the admin shell link. The server and the admin guard decide what the link opens. */
  protected readonly isAdmin = computed(() => {
    const roles = this.auth.account()?.roles ?? [];
    return roles.includes('Admin') || roles.includes('SuperAdmin');
  });

  protected readonly themeChoices: readonly Choice<ThemeSetting>[] = [
    { value: 'system', label: 'تلقائي', dir: 'rtl' },
    { value: 'dark', label: 'ليلي', dir: 'rtl' },
    { value: 'light', label: 'فاتح', dir: 'rtl' },
  ];

  protected readonly digitChoices: readonly Choice<DigitsSetting>[] = [
    { value: 'ar', label: '١٢٣', dir: 'rtl' },
    { value: 'latn', label: '123', dir: 'ltr' },
  ];

  protected readonly zikrSizeChoices: readonly Choice<ZikrSizeSetting>[] = [
    { value: 18, label: 'صغير', dir: 'rtl' },
    { value: 21, label: 'عادي', dir: 'rtl' },
    { value: 24, label: 'كبير', dir: 'rtl' },
    { value: 28, label: 'أكبر', dir: 'rtl' },
  ];

  protected readonly fontScaleChoices: readonly Choice<FontScaleSetting>[] = [
    { value: 0.9, label: 'صغير', dir: 'rtl' },
    { value: 1, label: 'عادي', dir: 'rtl' },
    { value: 1.15, label: 'كبير', dir: 'rtl' },
  ];

  protected setDigits(value: DigitsSetting): void {
    void this.store.setSetting('digits', value);
  }

  protected setZikrSize(value: ZikrSizeSetting): void {
    void this.store.setSetting('zikrSize', value);
  }

  protected setFontScale(value: FontScaleSetting): void {
    void this.store.setSetting('fontScale', value);
  }

  protected setAllowEncouragement(value: boolean): void {
    void this.store.setSetting('allowEncouragement', value);
  }

  protected setHaptics(value: boolean): void {
    void this.store.setSetting('hapticsEnabled', value);
    if (value) {
      this.haptics.tap();
    }
  }

  protected installApp(): void {
    void this.installer.install();
  }
}
