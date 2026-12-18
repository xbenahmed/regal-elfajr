import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { MyGroupRank } from '../../../core/models';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

@Component({
  selector: 'app-rank-tiles',
  imports: [ArDigitsPipe, RouterLink],
  templateUrl: './rank-tiles.component.html',
  styleUrl: './rank-tiles.component.scss',
})
export class RankTilesComponent {
  readonly groupRank = input<MyGroupRank | null>(null);
  readonly globalRank = input<number | null>(null);
}
