import pushReminders from '../../../../shared/push-reminders.json';
import {
  DEFAULT_FAJR_LOG_REMINDER,
  DEFAULT_REMINDERS,
  FAJR_LOG_AFTER_MINUTES,
  REMINDER_MINUTES,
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

  it('defaults fajr to 30 minutes and leaves the other prayers off', () => {
    expect(DEFAULT_REMINDERS).toEqual({ fajr: 30, dhuhr: null, asr: null, maghrib: null, isha: null });
  });

  it('keeps the «سجّل فجرك» reminder off by default, 20 minutes after Fajr', () => {
    expect(DEFAULT_FAJR_LOG_REMINDER).toBe(false);
    expect(FAJR_LOG_AFTER_MINUTES).toBe(20);
  });
});
