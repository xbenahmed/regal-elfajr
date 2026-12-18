import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { sacred } from '../../core/sacred-texts';
import { StarIconComponent } from '../star-icon/star-icon.component';
import { CREDIT } from './credit.config';

@Component({
  imports: [RouterLink, StarIconComponent],
  selector: 'app-credit',
  styleUrl: './credit.component.scss',
  templateUrl: './credit.component.html',
})
export class CreditComponent {
  readonly variant = input.required<'footer' | 'card' | 'sidebar'>();
  protected readonly credit = CREDIT;
  protected readonly dua = sacred('credit-dua').text;
}
