import pushReminders from '../../../../shared/push-reminders.json';
import {
  AZKAR_REMINDER_MINUTES,
  DEFAULT_AZKAR_REMINDERS,
  DEFAULT_FAJR_LOG_REMINDER,
  DEFAULT_REMINDERS,
  FAJR_LOG_AFTER_MINUTES,
  REMINDER_MINUTES,
  azkarMinuteLabel,
  reminderLabel,
} from './reminders';

describe('reminders', () => {
  it('has a label for every allowed minute, including 0 (at the adhan)', () => {
    expect(REMINDER_MINUTES).toContain(0);
    for (const m of REMINDER_MINUTES) {
      expect(pushReminders.minuteLabels[String(m) as keyof typeof pushReminders.minuteLabels]).toBeTruthy();
      expect(reminderLabel(m)).toBeTruthy();
    }
    expect(reminderLabel(0)).toBe('وقت الأذان');
  });

  it('defaults all five prayers to adhan time (0) and morning/evening azkar to 30 minutes', () => {
    expect(DEFAULT_REMINDERS).toEqual({ fajr: 0, dhuhr: 0, asr: 0, maghrib: 0, isha: 0 });
    expect(DEFAULT_AZKAR_REMINDERS).toEqual({ am: 30, pm: 30 });
    expect(AZKAR_REMINDER_MINUTES).toEqual([15, 30, 60]);
    expect(azkarMinuteLabel(30)).toBe('نص ساعة');
  });

  it('keeps the «سجّل فجرك» reminder off by default, 20 minutes after Fajr', () => {
    expect(DEFAULT_FAJR_LOG_REMINDER).toBe(false);
    expect(FAJR_LOG_AFTER_MINUTES).toBe(20);
  });
});
