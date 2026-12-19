import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TodayData } from '../today-data';

/** Two side-by-side 96px Azkar tiles directly below the Fajr card (C2). */
@Component({
  imports: [RouterLink],
  selector: 'app-azkar-tiles',
  styleUrl: './azkar-tiles.component.scss',
  templateUrl: './azkar-tiles.component.html',
})
export class AzkarTilesComponent {
  private readonly data = inject(TodayData);

  protected readonly showAm = computed(() => this.data.enabled().has('azkar_am'));
  protected readonly showPm = computed(() => this.data.enabled().has('azkar_pm'));
  protected readonly amDone = computed(() => (this.data.value('azkar_am') ?? 0) >= 1);
  protected readonly pmDone = computed(() => (this.data.value('azkar_pm') ?? 0) >= 1);
}
