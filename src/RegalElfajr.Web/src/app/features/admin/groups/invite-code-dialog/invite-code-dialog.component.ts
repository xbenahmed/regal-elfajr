import { Component, ElementRef, inject, output, signal, viewChild } from '@angular/core';
import { authErrorText } from '../../../../core/auth-errors';
import { AdminApiService } from '../../admin-api.service';

/**
 * «كود جديد»: the confirm, then the new invite code. Used from a group card (admin)
 * and from the group dialog (super admin).
 */
@Component({
  selector: 'app-invite-code-dialog',
  styleUrl: './invite-code-dialog.component.scss',
  templateUrl: './invite-code-dialog.component.html',
})
export class InviteCodeDialogComponent {
  private readonly api = inject(AdminApiService);

  /** Emits the new code once the server has issued it. */
  readonly regenerated = output<string>();

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  private groupId = '';
  protected readonly groupName = signal('');
  protected readonly busy = signal(false);
  protected readonly code = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  open(group: { id: string; name: string }): void {
    this.groupId = group.id;
    this.groupName.set(group.name);
    this.busy.set(false);
    this.code.set(null);
    this.error.set(null);
    this.dialog().nativeElement.showModal();
  }

  protected async regenerate(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const result = await this.api.regenerateCode(this.groupId);
    this.busy.set(false);
    if (!result.ok) {
      this.error.set(authErrorText(result.error));
      return;
    }
    this.code.set(result.value.inviteCode);
    this.regenerated.emit(result.value.inviteCode);
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }
}
