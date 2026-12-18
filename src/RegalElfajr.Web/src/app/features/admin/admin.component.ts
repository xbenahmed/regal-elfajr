import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { authErrorText } from '../../core/auth-errors';
import { CreditComponent } from '../../shared/credit/credit.component';
import { AdminScopeStore } from './admin-scope.store';

/** The admin shell: the sidebar, then the page. The pages render only once `/api/admin/me` has answered. */
@Component({
  imports: [CreditComponent, RouterLink, RouterLinkActive, RouterOutlet],
  selector: 'app-admin',
  styleUrl: './admin.component.scss',
  templateUrl: './admin.component.html',
})
export class AdminComponent {
  protected readonly store = inject(AdminScopeStore);
  protected readonly authErrorText = authErrorText;

  constructor() {
    void this.store.load();
  }

  protected retry(): void {
    void this.store.load();
  }
}
