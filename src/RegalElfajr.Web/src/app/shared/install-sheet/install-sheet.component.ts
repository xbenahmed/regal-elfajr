import { Component, inject } from '@angular/core';
import { InstallPromptService } from '../../core/install-prompt.service';
import { ToastService } from '../../core/toast.service';

/** Bottom sheet with step-by-step install instructions for iOS Safari, non-Safari iOS, and manual desktop/Android. */
@Component({
  selector: 'app-install-sheet',
  styleUrl: './install-sheet.component.scss',
  templateUrl: './install-sheet.component.html',
})
export class InstallSheetComponent {
  protected readonly installer = inject(InstallPromptService);
  private readonly toast = inject(ToastService);

  protected readonly canCopy = typeof navigator !== 'undefined' && typeof navigator.clipboard?.writeText === 'function';

  protected async copyLink(): Promise<void> {
    if (!this.canCopy || typeof window === 'undefined') return;
    try {
      await navigator.clipboard.writeText(window.location.origin);
      this.toast.show('اتنسخ اللينك', 2500);
    } catch {
      this.toast.show('تعذّر النسخ', 2500);
    }
  }

  protected close(): void {
    this.installer.closeSheet();
  }
}
