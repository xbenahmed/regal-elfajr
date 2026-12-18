import { Component, input } from '@angular/core';

@Component({
  imports: [],
  selector: 'app-star-icon',
  styleUrl: './star-icon.component.scss',
  templateUrl: './star-icon.component.html',
})
export class StarIconComponent {
  readonly size = input<number>(14);
}
