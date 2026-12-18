import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ClockService } from '../../../core/clock.service';
import { LocalStore } from '../../../core/local-store.service';
import { PushService } from '../../../core/push.service';
import { pushCardVisible } from '../today-prompt.rules';
import { shouldShowSaveBanner } from './save-banner.rules';

/**
 * «احفظ تقدّمي» card on the Today screen. Guests only for now; hidden for 72 h after a dismiss.
 * Waits while the push card is visible: only one prompt at a time.
 */
@Component({
  imports: [RouterLink],
  selector: 'app-save-banner',
  styleUrl: './save-banner.component.scss',
  templateUrl: './save-banner.component.html',
})
export class SaveBannerComponent {
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);
  private readonly push = inject(PushService);

  protected readonly visible = computed(() => {
    const settings = this.store.settings();
    const now = this.clock.now();
    const pushCardShown = pushCardVisible(
      this.push.state(),
      this.push.ready(),
      settings.pushCardDismissedAt,
      settings.pushUnavailableAt,
      now,
    );
    return (
      this.store.ready() &&
      shouldShowSaveBanner(settings.firstOpenedAt, settings.saveBannerDismissedAt, now, settings.account !== null) &&
      !pushCardShown
    );
  });

  protected dismiss(): void {
    void this.store.setSetting('saveBannerDismissedAt', new Date().toISOString());
  }
}
