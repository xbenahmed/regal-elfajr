import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth.service';

/** «حسابي» for a guest: the save-progress notice. For a signed-in user whose session expired: the sign-in prompt. */
@Component({
  imports: [RouterLink],
  selector: 'app-guest-card',
  styleUrl: './guest-card.component.scss',
  templateUrl: './guest-card.component.html',
})
export class GuestCardComponent {
  protected readonly auth = inject(AuthService);
}
