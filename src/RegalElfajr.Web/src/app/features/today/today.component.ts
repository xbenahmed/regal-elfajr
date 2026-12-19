import { Component } from '@angular/core';
import { AzkarTilesComponent } from './azkar-tiles/azkar-tiles.component';
import { FajrCardComponent } from './fajr-card/fajr-card.component';
import { InstallCardComponent } from './install-card/install-card.component';
import { PushCardComponent } from './push-card/push-card.component';
import { SaveBannerComponent } from './save-banner/save-banner.component';
import { StreakCardComponent } from './streak-card/streak-card.component';
import { TodayData } from './today-data';
import { TodayHeaderComponent } from './today-header/today-header.component';
import { WirdListComponent } from './wird-list/wird-list.component';

/** Today screen: compact header, Fajr check-in, azkar tiles, streak, the day's wird and the save-progress banner. */
@Component({
  imports: [
    TodayHeaderComponent,
    FajrCardComponent,
    AzkarTilesComponent,
    InstallCardComponent,
    PushCardComponent,
    StreakCardComponent,
    WirdListComponent,
    SaveBannerComponent,
  ],
  providers: [TodayData],
  selector: 'app-today',
  styleUrl: './today.component.scss',
  templateUrl: './today.component.html',
})
export class TodayComponent {}
