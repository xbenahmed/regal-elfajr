import { Component, computed, inject, signal } from '@angular/core';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { PRAYER_LABELS } from '../../../core/habits';
import { LocalStore } from '../../../core/local-store.service';
import { EnableResult, PushService, TestResult } from '../../../core/push.service';
import { REMINDER_MINUTES, REMINDER_PRAYERS, ReminderMinutes, ReminderPrayer, reminderLabel } from '../../../core/reminders';

/** Result lines for a failed enable() (Appendix A §1). 'on' needs no line: the state flips to on. */
const ENABLE_LINES: Record<Exclude<EnableResult, 'on'>, string> = {
  denied: 'الإشعارات اتقفلت من المتصفح. تقدر تفتحها بعدين من إعدادات الموقع.',
  offline: 'محتاج نت عشان نفعّل الإشعارات أول مرة.',
  unavailable: 'الإشعارات مش متاحة دلوقتي، جرّب تاني بعدين.',
  error: 'مقدرناش نفعّل الإشعارات دلوقتي. جرّب تاني كمان شوية.',
};

/** Result lines for the test button (Appendix A §3). */
const TEST_LINES: Record<TestResult, string> = {
  sent: 'بعتنالك إشعار تجربة. لو ماوصلش خلال دقيقة، راجع إعدادات الإشعارات في الموبايل.',
  'rate-limited': 'استنى شوية وجرّب تاني.',
  gone: 'الاشتراك وقف، فعّل الإشعارات تاني.',
  offline: 'محتاج نت عشان نجرّب.',
  error: 'حصلت مشكلة، جرّب تاني كمان شوية.',
};

/** Default minutes when a prayer is switched on (Appendix B / plan decision 12). */
const DEFAULT_ON_MINUTES: ReminderMinutes = 30;

/** «حسابي» → «الإشعارات»: the prayer reminder settings. The host always renders so /account#notifications can scroll to it. */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-notification-settings',
  styleUrl: './notification-settings.component.scss',
  templateUrl: './notification-settings.component.html',
})
export class NotificationSettingsComponent {
  protected readonly push = inject(PushService);
  protected readonly store = inject(LocalStore);

  protected readonly prayers = REMINDER_PRAYERS.map(key => ({ key, label: PRAYER_LABELS[key] }));
  protected readonly minutes: readonly ReminderMinutes[] = REMINDER_MINUTES;
  protected readonly reminderLabel = reminderLabel;

  protected readonly busy = signal(false);
  protected readonly enableLine = signal<string | null>(null);
  protected readonly testBusy = signal(false);
  protected readonly testLine = signal<string | null>(null);

  protected readonly noneOn = computed(() => REMINDER_PRAYERS.every(p => this.push.reminders()[p] === null));

  protected async toggleMaster(): Promise<void> {
    if (this.push.state() === 'on') {
      this.enableLine.set(null);
      await this.push.disable();
      return;
    }
    // Called straight from the tap: the permission prompt needs the user activation.
    this.busy.set(true);
    const result = await this.push.enable();
    this.busy.set(false);
    this.enableLine.set(result === 'on' ? null : ENABLE_LINES[result]);
  }

  protected togglePrayer(prayer: ReminderPrayer, on: boolean): void {
    void this.push.setReminder(prayer, on ? DEFAULT_ON_MINUTES : null);
  }

  protected setMinutes(prayer: ReminderPrayer, minutes: ReminderMinutes): void {
    void this.push.setReminder(prayer, minutes);
  }

  protected toggleFajrLog(): void {
    void this.push.setFajrLogReminder(!this.push.fajrLogReminder());
  }

  protected async sendTest(): Promise<void> {
    this.testBusy.set(true);
    const result = await this.push.sendTest();
    this.testBusy.set(false);
    this.testLine.set(TEST_LINES[result]);
  }
}
