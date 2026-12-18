import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { GroupsService } from '../../core/groups.service';
import { BottomNavComponent } from '../bottom-nav/bottom-nav.component';

@Component({
  imports: [RouterOutlet, BottomNavComponent],
  selector: 'app-tab-layout',
  styleUrl: './tab-layout.component.scss',
  templateUrl: './tab-layout.component.html',
})
export class TabLayoutComponent {
  constructor() {
    // Starts «مجموعتي» and the inbox (it injects InboxService) for a signed-in user: they refresh in the background
    // so the caches are fresh when the device goes offline. Here, not at app start, to keep them out of the initial JS.
    inject(GroupsService);
  }
}
