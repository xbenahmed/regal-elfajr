import { Component, computed, inject } from '@angular/core';
import { ClockService } from '../../core/clock.service';
import { LocalStore } from '../../core/local-store.service';
import { StarIconComponent } from '../../shared/star-icon/star-icon.component';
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
    StarIconComponent,
  ],
  providers: [TodayData],
  selector: 'app-today',
  styleUrl: './today.component.scss',
  templateUrl: './today.component.html',
})
export class TodayComponent {
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);

  private readonly todayLogs = this.store.watchLogs(() => ({
    from: this.clock.today(),
    to: this.clock.today(),
  }));

  /** True when every enabled daily habit has been completed today. */
  protected readonly wirdComplete = computed(() => {
    const { enabledHabits, quranGoal } = this.store.settings();
    if (enabledHabits.length === 0) {
      return false;
    }
    const byKey = new Map((this.todayLogs() ?? []).map(l => [l.habitKey, l.value]));
    const daily = enabledHabits.filter(k => k !== 'fast_mon_thu' && k !== 'fast_white' && k !== 'fast_ramadan');
    if (daily.length === 0) {
      return false;
    }
    return daily.every(key => {
      const val = byKey.get(key);
      if (val === undefined) {
        return false;
      }
      if (key === 'quran') {
        return val >= quranGoal;
      }
      if (key === 'fajr' || key === 'dhuhr' || key === 'asr' || key === 'maghrib' || key === 'isha') {
        return val === 1 || val === 2;
      }
      return val === 1;
    });
  });
}
