import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { InboxService } from '../../core/inbox.service';

@Component({
  imports: [RouterLink, RouterLinkActive],
  selector: 'app-bottom-nav',
  styleUrl: './bottom-nav.component.scss',
  templateUrl: './bottom-nav.component.html',
})
export class BottomNavComponent {
  /** A dot on «مجموعتي» while the member has unread messages. */
  protected readonly inbox = inject(InboxService);
}
