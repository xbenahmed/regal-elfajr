import { Component, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { AuthService } from '../../../core/auth.service';
import { normalizeInviteCode } from '../../../core/invite-code';
import { LocalStore } from '../../../core/local-store.service';

/**
 * `/join/:code`. Makes no request: a guest's code waits on the device until the register or login step, a member
 * goes to «مجموعتي» with the code in the query. An invalid code goes to «مجموعتي».
 */
@Component({
  selector: 'app-join-link',
  template: '',
})
export class JoinLinkComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly store = inject(LocalStore);
  private readonly auth = inject(AuthService);

  constructor() {
    void this.go();
  }

  private async go(): Promise<void> {
    const code = normalizeInviteCode(this.route.snapshot.paramMap.get('code'));
    await this.store.loaded;

    if (!code) {
      await this.router.navigateByUrl('/groups', { replaceUrl: true });
      return;
    }
    if (!this.auth.signedIn()) {
      await this.store.setSettings({ pendingJoinCode: code });
      await this.router.navigateByUrl('/register', { replaceUrl: true });
      return;
    }
    await this.router.navigate(['/groups'], { queryParams: { code }, replaceUrl: true });
  }
}
