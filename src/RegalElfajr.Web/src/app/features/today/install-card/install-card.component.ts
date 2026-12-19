import { Component, inject, signal } from '@angular/core';
import { InstallPromptService } from '../../../core/install-prompt.service';
import { InstallSheetComponent } from '../../../shared/install-sheet/install-sheet.component';

/** Dismissible Today card offering native Chrome/Edge installation or iOS Safari install instructions. */
@Component({
  imports: [InstallSheetComponent],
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

  protected openIos(): void {
    this.installer.openSheet();
  }

  protected dismiss(): void {
    void this.installer.dismiss();
  }

  protected dismissIos(): void {
    void this.installer.dismissIos();
  }
}
