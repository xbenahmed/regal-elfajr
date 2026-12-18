import { Component, inject, signal } from '@angular/core';
import { InstallPromptService } from '../../../core/install-prompt.service';

/** Dismissible Today card offering native Chrome/Edge PWA installation when supported. */
@Component({
  selector: 'app-install-card',
  styleUrl: './install-card.component.scss',
  templateUrl: './install-card.component.html',
})
export class InstallCardComponent {
  protected readonly installer = inject(InstallPromptService);
  protected readonly busy = signal(false);

  protected async triggerInstall(): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    try {
      await this.installer.install();
    } finally {
      this.busy.set(false);
    }
  }

  protected dismiss(): void {
    void this.installer.dismiss();
  }
}
