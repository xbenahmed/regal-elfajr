import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

/** Segmented switch between «مجموعاتي» and «لوحة الشرف» inside the My Group tab. */
@Component({
  imports: [RouterLink, RouterLinkActive],
  selector: 'app-group-tabs',
  styles: `
    :host { display: block; }
    .seg {
      display: flex;
      padding: 3px;
      border-radius: 14px;
      border: 1px solid var(--ln);
      background: var(--sf);
    }
    a {
      flex: 1;
      display: flex;
      align-items: center;
      justify-content: center;
      min-block-size: 44px;
      border-radius: 10px;
      color: var(--tx3);
      font-size: var(--fs-label);
      font-weight: 600;
      text-decoration: none;
    }
    a.active {
      background: var(--gbg);
      color: var(--ong);
    }
  `,
  template: `
    <nav class="seg" aria-label="أقسام مجموعتي">
      <a routerLink="/groups" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">مجموعاتي</a>
      <a routerLink="/groups/honor" routerLinkActive="active">لوحة الشرف</a>
    </nav>
  `,
})
export class GroupTabsComponent {}
