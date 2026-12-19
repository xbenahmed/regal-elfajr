// Reminder options are shared with the API: src/shared/push-reminders.json. Edit the JSON, not this file.
import reminderConfig from '../../../../shared/push-reminders.json';

export type ReminderPrayer = 'fajr' | 'dhuhr' | 'asr' | 'maghrib' | 'isha';

/** Minutes before the prayer. 0 = at the adhan. */
export type ReminderMinutes = 0 | 5 | 10 | 15 | 30 | 45 | 60;

export type Reminders = Record<ReminderPrayer, ReminderMinutes | null>;

export type AzkarPeriod = 'am' | 'pm';
export type AzkarMinutes = 15 | 30 | 60;
export type AzkarReminders = Record<AzkarPeriod, AzkarMinutes | null>;

interface ReminderConfig {
  prayers: { key: string; label: string }[];
  allowedMinutes: number[];
  defaults: Record<ReminderPrayer, number | null>;
  minuteLabels: Record<string, string>;
  fajrLog: { afterMinutes: number; default: boolean };
  azkar: {
    allowedMinutes: number[];
    defaults: Record<AzkarPeriod, number | null>;
    labels: Record<AzkarPeriod, string>;
    minuteLabels: Record<string, string>;
  };
}

const config: ReminderConfig = reminderConfig;

export const REMINDER_PRAYERS: readonly ReminderPrayer[] = config.prayers.map(
  p => p.key as ReminderPrayer,
);

export const REMINDER_MINUTES: readonly ReminderMinutes[] = config.allowedMinutes as ReminderMinutes[];

export const DEFAULT_REMINDERS: Reminders = {
  fajr: config.defaults.fajr as ReminderMinutes | null,
  dhuhr: config.defaults.dhuhr as ReminderMinutes | null,
  asr: config.defaults.asr as ReminderMinutes | null,
  maghrib: config.defaults.maghrib as ReminderMinutes | null,
  isha: config.defaults.isha as ReminderMinutes | null,
};

export const AZKAR_REMINDER_MINUTES: readonly AzkarMinutes[] = config.azkar.allowedMinutes as AzkarMinutes[];

export const DEFAULT_AZKAR_REMINDERS: AzkarReminders = {
  am: config.azkar.defaults.am as AzkarMinutes | null,
  pm: config.azkar.defaults.pm as AzkarMinutes | null,
};

/** «سجّل فجرك» reminder: minutes after Fajr, and whether it is on by default (off). */
export const FAJR_LOG_AFTER_MINUTES: number = config.fajrLog.afterMinutes;
export const DEFAULT_FAJR_LOG_REMINDER: boolean = config.fajrLog.default;

export function reminderLabel(minutes: ReminderMinutes): string {
  return config.minuteLabels[String(minutes)] ?? String(minutes);
}

export function azkarReminderLabel(period: AzkarPeriod): string {
  return config.azkar.labels[period] ?? period;
}

export function azkarMinuteLabel(minutes: AzkarMinutes): string {
  return config.azkar.minuteLabels[String(minutes)] ?? String(minutes);
}
