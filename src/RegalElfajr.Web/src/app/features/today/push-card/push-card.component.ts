import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { ClockService } from '../../../core/clock.service';
import { LocalStore } from '../../../core/local-store.service';
import { DEFAULT_REMINDERS, ReminderMinutes, reminderLabel } from '../../../core/reminders';
import { EnableResult, PushService } from '../../../core/push.service';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { pushCardVisible, reminderPrefix } from '../today-prompt.rules';

/** How long the «تمام» line stays before the card goes away (the state is `on` by then). */
const SUCCESS_MS = 4000;

/** Appendix A §1 result lines. `on` is handled by the timer, `denied` has no button. */
const MESSAGES: Partial<Record<EnableResult, string>> = {
  on: 'تمام، هنفكّرك قبل الفجر بنص ساعة.',
  denied: 'الإشعارات اتقفلت من المتصفح. تقدر تفتحها بعدين من إعدادات الموقع.',
  offline: 'محتاج نت عشان نفعّل الإشعارات أول مرة.',
  unavailable: 'الإشعارات مش متاحة دلوقتي، جرّب تاني بعدين.',
  error: 'مقدرناش نفعّل الإشعارات دلوقتي. جرّب تاني كمان شوية.',
};

/**
 * Today prompt that turns prayer reminders on (PRD §12). Above the streak card, under the Fajr card.
 * Button calls PushService.enable() straight from the tap; iPhone users outside the Home Screen app get the steps instead.
 */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-push-card',
  styleUrl: './push-card.component.scss',
  templateUrl: './push-card.component.html',
})
export class PushCardComponent {
  private readonly push = inject(PushService);
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);

  /** The last enable() result; keeps the card on screen so its line can be read. */
  private readonly result = signal<EnableResult | null>(null);
  protected readonly busy = signal(false);
  private successTimer: ReturnType<typeof setTimeout> | undefined;

  protected readonly ios = computed(() => this.push.state() === 'ios-install-first');
  protected readonly message = computed(() => {
    const r = this.result();
    return r === null ? null : (MESSAGES[r] ?? null);
  });
  protected readonly showButton = computed(() => {
    const r = this.result();
    return r !== 'denied' && r !== 'on';
  });

  protected readonly fajrLabel = DEFAULT_REMINDERS.fajr === null ? '' : reminderLabel(DEFAULT_REMINDERS.fajr as ReminderMinutes);
  protected readonly fajrPrefix = reminderPrefix(this.fajrLabel);

  protected readonly visible = computed(() => {
    if (!this.store.ready()) {
      return false;
    }
    if (this.result() !== null) {
      return true;
    }
    const settings = this.store.settings();
    return pushCardVisible(
      this.push.state(),
      this.push.ready(),
      settings.pushCardDismissedAt,
      settings.pushUnavailableAt,
      this.clock.now(),
    );
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.successTimer));
  }

  /** Permission is requested inside this tap: enable() is called before any await here. */
  protected async enable(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    let result: EnableResult;
    try {
      result = await this.push.enable();
    } catch {
      result = 'error';
    }
    this.busy.set(false);
    clearTimeout(this.successTimer);
    this.result.set(result);
    if (result === 'on') {
      this.successTimer = setTimeout(() => this.result.set(null), SUCCESS_MS);
    }
  }

  protected dismiss(): void {
    clearTimeout(this.successTimer);
    this.result.set(null);
    void this.store.setSetting('pushCardDismissedAt', new Date().toISOString());
  }
}
