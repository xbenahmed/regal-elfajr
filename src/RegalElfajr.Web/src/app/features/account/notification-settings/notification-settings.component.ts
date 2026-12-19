import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { PRAYER_LABELS } from '../../../core/habits';
import { LocalStore } from '../../../core/local-store.service';
import { formatClock } from '../../../core/prayer-times.service';
import { EnableResult, PushService, TestOutcome, TestResult } from '../../../core/push.service';
import {
  AZKAR_REMINDER_MINUTES,
  AzkarMinutes,
  AzkarPeriod,
  REMINDER_MINUTES,
  REMINDER_PRAYERS,
  ReminderMinutes,
  ReminderPrayer,
  azkarMinuteLabel,
  azkarReminderLabel,
  reminderLabel,
} from '../../../core/reminders';
import { userTimeZone } from '../../../core/time-zone';

const ENABLE_LINES: Record<Exclude<EnableResult, 'on'>, string> = {
  denied: 'الإشعارات اتقفلت من المتصفح. تقدر تفتحها بعدين من إعدادات الموقع.',
  offline: 'محتاج نت عشان نفعّل الإشعارات أول مرة.',
  unavailable: 'الإشعارات مش متاحة دلوقتي، جرّب تاني بعدين.',
  error: 'مقدرناش نفعّل الإشعارات دلوقتي. جرّب تاني كمان شوية.',
};

const TEST_LINES: Record<TestResult, string> = {
  sent: 'بعتنالك إشعار تجربة. لو ماوصلش خلال دقيقة، راجع إعدادات الإشعارات في الموبايل.',
  'rate-limited': 'استنى شوية وجرّب تاني.',
  gone: 'الاشتراك وقف، فعّل الإشعارات تاني.',
  offline: 'محتاج نت عشان نجرّب.',
  error: 'حصلت مشكلة، جرّب تاني كمان شوية.',
};

const SCHED_TEST_LINES: Record<TestResult, string> = {
  sent: 'اتجدول تذكير تجريبي بعد دقيقتين من نفس مسار الصلاة.',
  'rate-limited': 'جرّبت أكتر من ٣ مرات في الساعة. استنى شوية.',
  gone: 'الاشتراك وقف، فعّل الإشعارات تاني.',
  offline: 'محتاج نت عشان نجدول التجربة.',
  error: 'حصلت مشكلة، جرّب تاني كمان شوية.',
};

const DEFAULT_ON_MINUTES: ReminderMinutes = 0;

/** «حسابي» → «الإشعارات»: prayer & azkar reminder settings plus test diagnostics. */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-notification-settings',
  styleUrl: './notification-settings.component.scss',
  templateUrl: './notification-settings.component.html',
})
export class NotificationSettingsComponent implements OnInit {
  protected readonly push = inject(PushService);
  protected readonly store = inject(LocalStore);

  protected readonly prayers = REMINDER_PRAYERS.map(key => ({ key, label: PRAYER_LABELS[key] }));
  protected readonly minutes: readonly ReminderMinutes[] = REMINDER_MINUTES;
  protected readonly azkarPeriods: readonly { key: AzkarPeriod; label: string; after: string }[] = [
    { key: 'am', label: azkarReminderLabel('am'), after: 'بعد الفجر بـ' },
    { key: 'pm', label: azkarReminderLabel('pm'), after: 'بعد العصر بـ' },
  ];
  protected readonly azkarMinutes: readonly AzkarMinutes[] = AZKAR_REMINDER_MINUTES;
  protected readonly reminderLabel = reminderLabel;
  protected readonly azkarMinuteLabel = azkarMinuteLabel;

  protected readonly busy = signal(false);
  protected readonly enableLine = signal<string | null>(null);
  protected readonly testBusy = signal(false);
  protected readonly testLine = signal<string | null>(null);
  protected readonly schedTestBusy = signal(false);
  protected readonly schedTestLine = signal<string | null>(null);

  protected readonly noneOn = computed(
    () =>
      REMINDER_PRAYERS.every(p => this.push.reminders()[p] === null)
      && this.push.azkarReminders().am === null
      && this.push.azkarReminders().pm === null
      && !this.push.fajrLogReminder(),
  );

  protected readonly nextReminderText = computed(() => {
    const diag = this.push.lastDiagnostic();
    if (!diag?.nextReminderAt || !diag.nextReminderLabel) return null;
    const t = formatClock(new Date(diag.nextReminderAt), userTimeZone());
    return `${diag.nextReminderLabel} · ${t.text} ${t.period}`;
  });

  ngOnInit(): void {
    if (this.push.state() === 'on') {
      void this.push.refreshDiagnostics();
    }
  }

  protected async toggleMaster(): Promise<void> {
    if (this.push.state() === 'on') {
      this.enableLine.set(null);
      await this.push.disable();
      return;
    }
    this.busy.set(true);
    const result = await this.push.enable();
    this.busy.set(false);
    this.enableLine.set(result === 'on' ? null : ENABLE_LINES[result]);
    if (result === 'on') {
      void this.push.refreshDiagnostics();
    }
  }

  protected togglePrayer(prayer: ReminderPrayer, on: boolean): void {
    void this.push.setReminder(prayer, on ? DEFAULT_ON_MINUTES : null);
  }

  protected setMinutes(prayer: ReminderPrayer, minutes: ReminderMinutes): void {
    void this.push.setReminder(prayer, minutes);
  }

  protected toggleAzkar(period: AzkarPeriod, on: boolean): void {
    void this.push.setAzkarReminder(period, on ? 30 : null);
  }

  protected setAzkarMinutes(period: AzkarPeriod, minutes: AzkarMinutes): void {
    void this.push.setAzkarReminder(period, minutes);
  }

  protected toggleFajrLog(): void {
    void this.push.setFajrLogReminder(!this.push.fajrLogReminder());
  }

  protected async sendTest(): Promise<void> {
    this.testBusy.set(true);
    const outcome: TestOutcome = await this.push.sendTest();
    this.testBusy.set(false);
    this.testLine.set(TEST_LINES[outcome.kind]);
  }

  protected async sendScheduledTest(): Promise<void> {
    this.schedTestBusy.set(true);
    const outcome: TestOutcome = await this.push.sendScheduledTest();
    this.schedTestBusy.set(false);
    this.schedTestLine.set(SCHED_TEST_LINES[outcome.kind]);
  }
}
